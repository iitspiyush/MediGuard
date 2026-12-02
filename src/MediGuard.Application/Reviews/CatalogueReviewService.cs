using MediGuard.Application.Auditing;
using MediGuard.Detection;
using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application.Reviews;

public sealed record ReviewSummary(
    int Id,
    DateTime RequestedAt,
    ReviewRunStatus Status,
    DateTime? CompletedAt,
    string? FailureReason,
    int MedicineCount,
    double MinimumScore,
    int PairCount,
    int PendingCount,
    int ConfirmedCount);

public sealed record PairSummary(
    int Id,
    string FirstBrandName,
    string SecondBrandName,
    double Score,
    bool LooksAlike,
    bool SoundsAlike,
    PairStatus Status);

/// <summary>A review with one page of its pairs (filtered by status when one is given), highest score first.</summary>
public sealed record ReviewDetails(ReviewSummary Summary, string RequestedBy, PagedResult<PairSummary> Pairs);

public sealed record PairMedicine(int Id, string BrandName, string? DosageForm, string Composition, string? Manufacturer);

public sealed record DecisionHistoryItem(DateTime DecidedAt, string Reviewer, PairStatus Outcome, string? Comment, string? Mitigation);

public sealed record PairDetails(
    int Id,
    int ReviewId,
    PairMedicine First,
    PairMedicine Second,
    SimilaritySignals Signals,
    IReadOnlyList<string> Reasons,
    PairStatus Status,
    Guid Version,
    IReadOnlyList<DecisionHistoryItem> Decisions);

/// <param name="ExpectedVersion">
/// The pair version the decision was made from (shown with the pair). When given, the
/// decision is refused if someone else has decided the pair since.
/// </param>
public sealed record DecisionInput(PairStatus Outcome, string? Comment, string? Mitigation, Guid? ExpectedVersion = null);

/// <summary>
/// Workflow 2: a hospital analyses its own catalogue for confusable pairs and records
/// human review decisions on each one. Runs are queued here and carried out by
/// <see cref="CatalogueReviewProcessor"/> in the background.
/// </summary>
public class CatalogueReviewService(
    IApplicationDbContext db, ICurrentUser currentUser, DetectionOptions options, AuditLog audit, IUserDirectory users, IReviewQueue queue)
{
    /// <summary>Queues a review of the caller's catalogue and returns its id.</summary>
    public async Task<int> RequestAsync(CancellationToken cancellationToken = default)
    {
        var organisationId = await OrganisationAccess.RequireAsync(db, currentUser, OrganisationType.Hospital, cancellationToken);

        var activeMedicines = await db.Medicines.CountAsync(m => m.OrganisationId == organisationId && m.WithdrawnAt == null, cancellationToken);
        if (activeMedicines < 2)
            throw new RequestValidationException("Add at least two medicines to the catalogue before running a review.");

        // One run at a time per hospital: a second would analyse the same catalogue again.
        if (await Reviews().AnyAsync(r => r.Status == ReviewRunStatus.Queued || r.Status == ReviewRunStatus.Running, cancellationToken))
            throw new RequestValidationException("A review of this catalogue is already queued or running. Wait for it to finish.");

        var review = new CatalogueReview(organisationId, currentUser.UserId!, options.ReviewMinimumScore);

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.CatalogueReviews.Add(review);
            await db.SaveChangesAsync(token);
            audit.Record("Review.Requested", nameof(CatalogueReview), review.Id, $"{activeMedicines} medicines queued for analysis.");
            await db.SaveChangesAsync(token);
        }, cancellationToken);

        queue.Notify();
        return review.Id;
    }

    public async Task<IReadOnlyList<ReviewSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await Reviews()
            .OrderByDescending(r => r.RequestedAt)
            .Select(r => new ReviewSummary(
                r.Id, r.RequestedAt, r.Status, r.CompletedAt, r.FailureReason, r.MedicineCount, r.MinimumScore, r.Pairs.Count,
                r.Pairs.Count(p => p.Status == PairStatus.Pending),
                r.Pairs.Count(p => p.Status == PairStatus.Confirmed)))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Null when the review does not exist or belongs to another organisation.</summary>
    public const int MaxPageSize = 200;

    public Task<ReviewDetails?> GetAsync(int reviewId, PairStatus? status, CancellationToken cancellationToken = default) =>
        GetAsync(reviewId, status, 1, MaxPageSize, cancellationToken);

    public async Task<ReviewDetails?> GetAsync(int reviewId, PairStatus? status, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var review = await Reviews()
            .Where(r => r.Id == reviewId)
            .Select(r => new
            {
                Summary = new ReviewSummary(
                    r.Id, r.RequestedAt, r.Status, r.CompletedAt, r.FailureReason, r.MedicineCount, r.MinimumScore, r.Pairs.Count,
                    r.Pairs.Count(p => p.Status == PairStatus.Pending),
                    r.Pairs.Count(p => p.Status == PairStatus.Confirmed)),
                r.RequestedByUserId
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (review is null)
            return null;

        var pairQuery = db.LasaPairs
            .AsNoTracking()
            .Where(p => p.CatalogueReviewId == reviewId && (status == null || p.Status == status));

        var total = await pairQuery.CountAsync(cancellationToken);
        var pairs = await pairQuery
            .OrderByDescending(p => p.Signals.Score)
            .ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new PairSummary(
                p.Id, p.FirstMedicine!.BrandName, p.SecondMedicine!.BrandName, p.Signals.Score,
                p.Signals.LooksAlike, p.Signals.SoundsAlike, p.Status))
            .ToListAsync(cancellationToken);

        var names = await users.GetDisplayNamesAsync([review.RequestedByUserId], cancellationToken);
        return new ReviewDetails(
            review.Summary, names.GetValueOrDefault(review.RequestedByUserId, "Unknown user"), new PagedResult<PairSummary>(pairs, page, pageSize, total));
    }

    /// <summary>Null when the pair does not exist or belongs to another organisation.</summary>
    public async Task<PairDetails?> GetPairAsync(int pairId, CancellationToken cancellationToken = default)
    {
        var pair = await db.LasaPairs
            .AsNoTracking()
            .Include(p => p.Decisions)
            .SingleOrDefaultAsync(p => p.Id == pairId && p.OrganisationId == currentUser.OrganisationId, cancellationToken);

        if (pair is null)
            return null;

        var medicines = await db.Medicines
            .AsNoTracking()
            .Where(m => m.Id == pair.FirstMedicineId || m.Id == pair.SecondMedicineId)
            .Select(m => new
            {
                m.Id,
                m.BrandName,
                m.DosageForm,
                m.Manufacturer,
                Lines = m.Ingredients.Select(i => new Composition.Line(i.Ingredient!.Name, i.Strength)).ToList()
            })
            .ToDictionaryAsync(m => m.Id, cancellationToken);

        var names = await users.GetDisplayNamesAsync(pair.Decisions.Select(d => d.ReviewerUserId), cancellationToken);

        PairMedicine Describe(int id)
        {
            var m = medicines[id];
            return new PairMedicine(m.Id, m.BrandName, m.DosageForm, Composition.Describe(m.Lines), m.Manufacturer);
        }

        return new PairDetails(
            pair.Id,
            pair.CatalogueReviewId,
            Describe(pair.FirstMedicineId),
            Describe(pair.SecondMedicineId),
            pair.Signals,
            pair.Reasons,
            pair.Status,
            pair.Version,
            pair.Decisions
                .OrderByDescending(d => d.DecidedAt)
                .Select(d => new DecisionHistoryItem(
                    d.DecidedAt, names.GetValueOrDefault(d.ReviewerUserId, "Unknown user"), d.Outcome, d.Comment, d.Mitigation))
                .ToList());
    }

    /// <summary>Returns false when the pair does not exist or belongs to another organisation.</summary>
    public async Task<bool> RecordDecisionAsync(int pairId, DecisionInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        await OrganisationAccess.RequireAsync(db, currentUser, OrganisationType.Hospital, cancellationToken);

        if (input.Outcome == PairStatus.Pending || !Enum.IsDefined(input.Outcome))
            throw new RequestValidationException("Choose whether to confirm, dismiss or escalate the pair.");
        if (input.Outcome == PairStatus.Dismissed && string.IsNullOrWhiteSpace(input.Comment))
            throw new RequestValidationException("Explain why the pair is being dismissed.");
        if (input.Comment?.Length > ReviewDecision.CommentMaxLength || input.Mitigation?.Length > ReviewDecision.MitigationMaxLength)
            throw new RequestValidationException("The comment or mitigation is too long.");

        var pair = await db.LasaPairs
            .Include(p => p.Decisions)
            .SingleOrDefaultAsync(p => p.Id == pairId && p.OrganisationId == currentUser.OrganisationId, cancellationToken);

        if (pair is null)
            return false;

        if (input.ExpectedVersion is { } expected && expected != pair.Version)
            throw new ConcurrencyConflictException(StaleDecisionMessage);

        var previousStatus = pair.Status;
        pair.RecordDecision(currentUser.UserId!, input.Outcome, input.Comment, input.Mitigation);
        audit.Record("Pair.Decided", nameof(LasaPair), pair.Id, $"{previousStatus} → {input.Outcome}.");

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another decision was saved between loading the pair and saving this one.
            throw new ConcurrencyConflictException(StaleDecisionMessage);
        }

        return true;
    }

    private const string StaleDecisionMessage =
        "Someone else recorded a decision on this pair after you opened it. Your decision was not saved; review the latest decision and try again.";

    private IQueryable<CatalogueReview> Reviews() =>
        db.CatalogueReviews.AsNoTracking().Where(r => r.OrganisationId == currentUser.OrganisationId);
}
