using MediGuard.Application.Auditing;
using MediGuard.Detection;
using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application.Screening;

public sealed record ScreeningInput(
    string ProposedName, IReadOnlyList<string> Ingredients, string? DosageForm, string? Strength, string? Notes);

public sealed record ScreeningSummary(
    int Id, string ProposedName, DateTime RequestedAt, int ComparedCount, int MatchCount, int PendingCount, int ConcernCount,
    double? TopScore, ScreeningStatus Status);

public sealed record ScreeningReport(
    int Id,
    string ProposedName,
    string NormalizedName,
    IReadOnlyList<string> Ingredients,
    string? DosageForm,
    string? Strength,
    string? Notes,
    DateTime RequestedAt,
    string RequestedBy,
    int ComparedCount,
    double MinimumScore,
    ScreeningStatus Status,
    IReadOnlyList<ScreeningReportMatch> Matches);

public sealed record ScreeningReportMatch(
    int Id,
    int Rank,
    int MedicineId,
    string BrandName,
    string? DosageForm,
    string Composition,
    string? Manufacturer,
    SimilaritySignals Signals,
    IReadOnlyList<string> Reasons,
    MatchAssessment Assessment,
    Guid Version,
    IReadOnlyList<ScreeningDecisionItem> Decisions,
    IReadOnlyList<string> Ingredients,
    string? Strength);

public sealed record ScreeningDecisionItem(DateTime DecidedAt, string DecidedBy, MatchAssessment Outcome, string? Comment);

/// <param name="ExpectedVersion">The match version the decision was made from; a mismatch means someone decided it since.</param>
public sealed record ScreeningDecisionInput(MatchAssessment Outcome, string? Comment, Guid? ExpectedVersion = null);

/// <summary>
/// Workflow 1: a pharmaceutical company screens a proposed brand name against the
/// reference catalogue, receives an explainable similarity report and records its
/// assessment of every listed match.
/// </summary>
public class ScreeningService(
    IApplicationDbContext db, ICurrentUser currentUser, LasaDetector detector, DetectionOptions options, AuditLog audit, IUserDirectory users)
{
    public async Task<int> ScreenAsync(ScreeningInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var organisationId = await OrganisationAccess.RequireAsync(db, currentUser, OrganisationType.PharmaceuticalCompany, cancellationToken);

        if (string.IsNullOrWhiteSpace(input.ProposedName) || NameNormalizer.Normalize(input.ProposedName).Length == 0)
            throw new RequestValidationException("The proposed name has no letters left once strength and dosage form are removed.");

        var request = new ScreeningRequest(
            organisationId, currentUser.UserId!, input.ProposedName, input.Ingredients, input.DosageForm, input.Strength, input.Notes,
            options.ScreeningMinimumScore);

        var catalogue = await DetectionMapping.LoadCatalogueAsync(db.Medicines.Where(m => m.OrganisationId == null && m.WithdrawnAt == null), cancellationToken);
        var profile = new MedicineProfile(request.ProposedName, request.ProposedIngredients, request.DosageForm, request.Strength);

        var matches = detector.Screen(profile, catalogue)
            .Select((candidate, index) => new ScreeningMatch(
                index + 1, candidate.MedicineId, DetectionMapping.ToSignals(candidate.Match), candidate.Match.Reasons));

        request.RecordResults(catalogue.Count, matches);

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ScreeningRequests.Add(request);
            await db.SaveChangesAsync(token);
            audit.Record("Screening.Created", nameof(ScreeningRequest), request.Id,
                $"\"{request.ProposedName}\" compared with {request.ComparedCount} reference medicines; {request.Matches.Count} matches.");
            await db.SaveChangesAsync(token);
        }, cancellationToken);

        return request.Id;
    }

    public async Task<IReadOnlyList<ScreeningSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.ScreeningRequests
            .AsNoTracking()
            .Where(r => r.OrganisationId == currentUser.OrganisationId)
            .OrderByDescending(r => r.RequestedAt)
            .Select(r => new
            {
                r.Id,
                r.ProposedName,
                r.RequestedAt,
                r.ComparedCount,
                MatchCount = r.Matches.Count,
                PendingCount = r.Matches.Count(m => m.Assessment == MatchAssessment.Pending),
                DiscussionCount = r.Matches.Count(m => m.Assessment == MatchAssessment.NeedsDiscussion),
                ConcernCount = r.Matches.Count(m => m.Assessment == MatchAssessment.Concern),
                TopScore = r.Matches.Max(m => (double?)m.Signals.Score)
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new ScreeningSummary(
                r.Id, r.ProposedName, r.RequestedAt, r.ComparedCount, r.MatchCount, r.PendingCount, r.ConcernCount, r.TopScore,
                ScreeningRequest.StatusOf(r.MatchCount, r.PendingCount, r.DiscussionCount)))
            .ToList();
    }

    /// <summary>Null when the screening does not exist or belongs to another organisation.</summary>
    public async Task<ScreeningReport?> GetReportAsync(int id, CancellationToken cancellationToken = default)
    {
        var request = await db.ScreeningRequests
            .AsNoTracking()
            .Include(r => r.Matches).ThenInclude(m => m.Decisions)
            .SingleOrDefaultAsync(r => r.Id == id && r.OrganisationId == currentUser.OrganisationId, cancellationToken);

        if (request is null)
            return null;

        var medicineIds = request.Matches.Select(m => m.MedicineId).ToList();
        var medicines = await db.Medicines
            .AsNoTracking()
            .Where(m => medicineIds.Contains(m.Id))
            .Select(m => new
            {
                m.Id,
                m.BrandName,
                m.DosageForm,
                m.Manufacturer,
                Lines = m.Ingredients.Select(i => new Composition.Line(i.Ingredient!.Name, i.Strength)).ToList()
            })
            .ToDictionaryAsync(m => m.Id, cancellationToken);

        var names = await users.GetDisplayNamesAsync(
            request.Matches.SelectMany(m => m.Decisions).Select(d => d.DecidedByUserId).Append(request.RequestedByUserId), cancellationToken);

        var matches = request.Matches
            .OrderBy(m => m.Rank)
            .Select(m =>
            {
                var medicine = medicines[m.MedicineId];
                return new ScreeningReportMatch(
                    m.Id, m.Rank, m.MedicineId, medicine.BrandName, medicine.DosageForm, Composition.Describe(medicine.Lines),
                    medicine.Manufacturer, m.Signals, m.Reasons, m.Assessment, m.Version,
                    m.Decisions
                        .OrderByDescending(d => d.DecidedAt)
                        .Select(d => new ScreeningDecisionItem(d.DecidedAt, names.GetValueOrDefault(d.DecidedByUserId, "Unknown user"), d.Outcome, d.Comment))
                        .ToList(),
                    medicine.Lines.Select(l => l.Name).Order(StringComparer.OrdinalIgnoreCase).ToList(),
                    Composition.Strength(medicine.Lines));
            })
            .ToList();

        return new ScreeningReport(
            request.Id,
            request.ProposedName,
            NameNormalizer.Normalize(request.ProposedName),
            request.ProposedIngredients,
            request.DosageForm,
            request.Strength,
            request.Notes,
            request.RequestedAt,
            names.GetValueOrDefault(request.RequestedByUserId, "Unknown user"),
            request.ComparedCount,
            request.MinimumScore,
            ScreeningRequest.StatusOf(
                request.Matches.Count,
                request.Matches.Count(m => m.Assessment == MatchAssessment.Pending),
                request.Matches.Count(m => m.Assessment == MatchAssessment.NeedsDiscussion)),
            matches);
    }

    /// <summary>
    /// Records the company's assessment of one listed match. Returns the screening id, or
    /// null when the match does not exist or belongs to another organisation.
    /// </summary>
    public async Task<int?> RecordDecisionAsync(int matchId, ScreeningDecisionInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var organisationId = await OrganisationAccess.RequireAsync(db, currentUser, OrganisationType.PharmaceuticalCompany, cancellationToken);

        if (input.Outcome == MatchAssessment.Pending || !Enum.IsDefined(input.Outcome))
            throw new RequestValidationException("Choose whether the match is a concern, not a concern, or needs discussion.");
        if (input.Outcome == MatchAssessment.NotAConcern && string.IsNullOrWhiteSpace(input.Comment))
            throw new RequestValidationException("Explain why the match is not a concern.");
        if (input.Comment?.Length > ScreeningDecision.CommentMaxLength)
            throw new RequestValidationException("The comment is too long.");

        var match = await db.ScreeningRequests
            .Where(r => r.OrganisationId == organisationId)
            .SelectMany(r => r.Matches)
            .Include(m => m.Decisions)
            .SingleOrDefaultAsync(m => m.Id == matchId, cancellationToken);

        if (match is null)
            return null;

        if (input.ExpectedVersion is { } expected && expected != match.Version)
            throw new ConcurrencyConflictException(StaleDecisionMessage);

        var previous = match.Assessment;
        match.RecordDecision(currentUser.UserId!, input.Outcome, input.Comment);
        audit.Record("Screening.MatchDecided", nameof(ScreeningMatch), match.Id,
            $"Screening #{match.ScreeningRequestId}, rank {match.Rank}: {previous} → {input.Outcome}.");

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException(StaleDecisionMessage);
        }

        return match.ScreeningRequestId;
    }

    private const string StaleDecisionMessage =
        "Someone else assessed this match after you opened the report. Your decision was not saved; review the latest decision and try again.";
}
