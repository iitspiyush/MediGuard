using MediGuard.Application.Auditing;
using MediGuard.Detection;
using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application.Reviews;

public sealed record ReviewSummary(
    int Id, DateTime StartedAt, int MedicineCount, double MinimumScore, int PairCount, int PendingCount, int ConfirmedCount);

public sealed record PairSummary(
    int Id,
    string FirstBrandName,
    string SecondBrandName,
    double Score,
    bool LooksAlike,
    bool SoundsAlike,
    PairStatus Status);

public sealed record ReviewDetails(ReviewSummary Summary, string StartedBy, IReadOnlyList<PairSummary> Pairs);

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
/// human review decisions on each one.
/// </summary>
public class CatalogueReviewService(
    IApplicationDbContext db, ICurrentUser currentUser, LasaDetector detector, DetectionOptions options, AuditLog audit, IUserDirectory users)
{
    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        var organisationId = await OrganisationAccess.RequireAsync(db, currentUser, OrganisationType.Hospital, cancellationToken);

        var catalogue = await DetectionMapping.LoadCatalogueAsync(db.Medicines.Where(m => m.OrganisationId == organisationId && m.WithdrawnAt == null), cancellationToken);
        if (catalogue.Count < 2)
            throw new RequestValidationException("Add at least two medicines to the catalogue before running a review.");

        var review = new CatalogueReview(organisationId, currentUser.UserId!, catalogue.Count, options.ReviewMinimumScore);
        foreach (var pair in detector.FindPairs(catalogue))
            review.AddPair(pair.FirstMedicineId, pair.SecondMedicineId, DetectionMapping.ToSignals(pair.Match), pair.Match.Reasons);

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.CatalogueReviews.Add(review);
            await db.SaveChangesAsync(token);
            audit.Record("Review.Run", nameof(CatalogueReview), review.Id,
                $"{review.MedicineCount} medicines analysed; {review.Pairs.Count} pairs flagged for review.");
            await db.SaveChangesAsync(token);
        }, cancellationToken);

        return review.Id;
    }

    public async Task<IReadOnlyList<ReviewSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await Reviews()
            .OrderByDescending(r => r.StartedAt)
            .Select(r => new ReviewSummary(
                r.Id, r.StartedAt, r.MedicineCount, r.MinimumScore, r.Pairs.Count,
                r.Pairs.Count(p => p.Status == PairStatus.Pending),
                r.Pairs.Count(p => p.Status == PairStatus.Confirmed)))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Null when the review does not exist or belongs to another organisation.</summary>
    public async Task<ReviewDetails?> GetAsync(int reviewId, PairStatus? status, CancellationToken cancellationToken = default)
    {
        var review = await Reviews()
            .Where(r => r.Id == reviewId)
            .Select(r => new
            {
                Summary = new ReviewSummary(
                    r.Id, r.StartedAt, r.MedicineCount, r.MinimumScore, r.Pairs.Count,
                    r.Pairs.Count(p => p.Status == PairStatus.Pending),
                    r.Pairs.Count(p => p.Status == PairStatus.Confirmed)),
                r.StartedByUserId
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (review is null)
            return null;

        var pairs = await db.LasaPairs
            .AsNoTracking()
            .Where(p => p.CatalogueReviewId == reviewId && (status == null || p.Status == status))
            .OrderByDescending(p => p.Signals.Score)
            .Select(p => new PairSummary(
                p.Id, p.FirstMedicine!.BrandName, p.SecondMedicine!.BrandName, p.Signals.Score,
                p.Signals.LooksAlike, p.Signals.SoundsAlike, p.Status))
            .ToListAsync(cancellationToken);

        var names = await users.GetDisplayNamesAsync([review.StartedByUserId], cancellationToken);
        return new ReviewDetails(review.Summary, names.GetValueOrDefault(review.StartedByUserId, "Unknown user"), pairs);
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
