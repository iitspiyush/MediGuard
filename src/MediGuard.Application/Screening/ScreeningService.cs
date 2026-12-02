using MediGuard.Application.Auditing;
using MediGuard.Detection;
using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application.Screening;

public sealed record ScreeningInput(
    string ProposedName, IReadOnlyList<string> Ingredients, string? DosageForm, string? Strength, string? Notes);

public sealed record ScreeningSummary(int Id, string ProposedName, DateTime RequestedAt, int ComparedCount, int MatchCount, double? TopScore);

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
    IReadOnlyList<ScreeningReportMatch> Matches);

public sealed record ScreeningReportMatch(
    int Rank,
    int MedicineId,
    string BrandName,
    string? DosageForm,
    string Composition,
    string? Manufacturer,
    SimilaritySignals Signals,
    IReadOnlyList<string> Reasons);

/// <summary>
/// Workflow 1: a pharmaceutical company screens a proposed brand name against the
/// reference catalogue and receives an explainable similarity report.
/// </summary>
public class ScreeningService(
    IApplicationDbContext db, ICurrentUser currentUser, LasaDetector detector, AuditLog audit, IUserDirectory users)
{
    public async Task<int> ScreenAsync(ScreeningInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var organisationId = await OrganisationAccess.RequireAsync(db, currentUser, OrganisationType.PharmaceuticalCompany, cancellationToken);

        if (string.IsNullOrWhiteSpace(input.ProposedName) || NameNormalizer.Normalize(input.ProposedName).Length == 0)
            throw new RequestValidationException("The proposed name has no letters left once strength and dosage form are removed.");

        var request = new ScreeningRequest(
            organisationId, currentUser.UserId!, input.ProposedName, input.Ingredients, input.DosageForm, input.Strength, input.Notes);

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
        return await db.ScreeningRequests
            .AsNoTracking()
            .Where(r => r.OrganisationId == currentUser.OrganisationId)
            .OrderByDescending(r => r.RequestedAt)
            .Select(r => new ScreeningSummary(
                r.Id, r.ProposedName, r.RequestedAt, r.ComparedCount, r.Matches.Count,
                r.Matches.Max(m => (double?)m.Signals.Score)))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Null when the screening does not exist or belongs to another organisation.</summary>
    public async Task<ScreeningReport?> GetReportAsync(int id, CancellationToken cancellationToken = default)
    {
        var request = await db.ScreeningRequests
            .AsNoTracking()
            .Include(r => r.Matches)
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

        var names = await users.GetDisplayNamesAsync([request.RequestedByUserId], cancellationToken);

        var matches = request.Matches
            .OrderBy(m => m.Rank)
            .Select(m =>
            {
                var medicine = medicines[m.MedicineId];
                return new ScreeningReportMatch(
                    m.Rank, m.MedicineId, medicine.BrandName, medicine.DosageForm, Composition.Describe(medicine.Lines),
                    medicine.Manufacturer, m.Signals, m.Reasons);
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
            matches);
    }
}
