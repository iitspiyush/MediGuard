using MediGuard.Application.Auditing;
using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application.Catalogue.Nrces;

public sealed record NrcesImportResult(
    bool DryRun,
    int? BatchId,
    int BrandRows,
    int RejectedRows,
    int Added,
    int Updated,
    int Unchanged,
    int StillWithdrawn,
    int WithdrawnAsMissing,
    int DemoWithdrawn,
    int NewIngredients,
    IReadOnlyList<string> Problems);

/// <summary>
/// Loads an NRCeS package into the shared reference catalogue. Records are matched on their NRCeS
/// brand identifier, so the import can be re-run with a newer package: new brands are added, changed
/// ones updated, and brands no longer in the package withdrawn. Nothing is deleted, because past
/// screening results refer to reference medicines. Reference medicines that were not loaded from a
/// source dictionary (the illustrative demo entries) are withdrawn the same way.
/// </summary>
public class NrcesImportService(IApplicationDbContext db, ICurrentUser currentUser, AuditLog audit)
{
    private const int ChunkSize = 2000;

    public async Task<NrcesImportResult> ImportAsync(NrcesPackage package, string packageName, bool dryRun, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!currentUser.IsInRole(Roles.Administrator) || currentUser.UserId is null)
            throw new UnauthorizedAccessException("Only a platform administrator can load reference data.");

        var incoming = package.Medicines.ToDictionary(m => m.BrandCode, StringComparer.Ordinal);

        var existing = (await db.Medicines
                .AsNoTracking()
                .Where(m => m.OrganisationId == null && m.SourceCode != null)
                .Select(m => new
                {
                    m.Id, m.SourceCode, m.SourceDescription, m.BrandName, m.DosageForm, m.Manufacturer, m.WithdrawnAt,
                    Lines = m.Ingredients.Select(i => new Composition.Line(i.Ingredient!.Name, i.Strength)).ToList()
                })
                .ToListAsync(cancellationToken))
            .ToDictionary(m => m.SourceCode!, StringComparer.Ordinal);

        var toAdd = incoming.Values.Where(m => !existing.ContainsKey(m.BrandCode)).ToList();
        var toUpdate = new List<(int Id, NrcesMedicine Source)>();
        var unchanged = 0;
        var stillWithdrawn = 0;
        foreach (var source in incoming.Values)
        {
            if (!existing.TryGetValue(source.BrandCode, out var current))
                continue;
            // A brand an administrator withdrew stays withdrawn even if the package still lists it.
            if (current.WithdrawnAt is not null)
                stillWithdrawn++;

            var same = current.SourceDescription == source.Description && current.BrandName == source.BrandName
                && current.DosageForm == source.DosageForm && current.Manufacturer == source.Manufacturer
                && Signature(current.Lines) == Signature(source.Ingredients.Select(i => new Composition.Line(IngredientNames.Canonicalize(i.Name), i.Strength)));
            if (same)
                unchanged++;
            else
                toUpdate.Add((current.Id, source));
        }

        var missingIds = existing.Values.Where(m => m.WithdrawnAt is null && !incoming.ContainsKey(m.SourceCode!)).Select(m => m.Id).ToList();
        var demoIds = await db.Medicines
            .Where(m => m.OrganisationId == null && m.SourceCode == null && m.WithdrawnAt == null)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);

        var ingredientNames = incoming.Values.SelectMany(m => m.Ingredients).Select(i => IngredientNames.Canonicalize(i.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var knownNames = await db.Ingredients.Select(i => i.Name).ToListAsync(cancellationToken);
        var newNames = ingredientNames.Except(knownNames, StringComparer.OrdinalIgnoreCase).ToList();

        var result = new NrcesImportResult(
            dryRun, null, package.BrandRows, package.RejectedRows, toAdd.Count, toUpdate.Count, unchanged, stillWithdrawn,
            missingIds.Count, demoIds.Count, newNames.Count, package.Problems);
        if (dryRun)
            return result;

        int batchId = 0;
        await db.ExecuteInTransactionAsync(async token =>
        {
            // The strategy may re-run this after a transient failure; start from a clean slate.
            db.ClearChangeTracker();

            var batch = new ImportBatch(NrcesPackageReader.SourceName, packageName, organisationId: null, currentUser.UserId);
            batch.RecordOutcome(toAdd.Count + toUpdate.Count, package.Problems, package.RejectedRows);
            db.ImportBatches.Add(batch);
            db.Ingredients.AddRange(newNames.Select(n => new Ingredient(n)));
            await db.SaveChangesAsync(token);
            batchId = batch.Id;

            var ingredients = await db.Ingredients.ToListAsync(token);
            var ingredientByName = ingredients.ToDictionary(i => i.Name, StringComparer.OrdinalIgnoreCase);

            foreach (var chunk in toAdd.Chunk(ChunkSize))
            {
                foreach (var source in chunk)
                {
                    var medicine = Medicine.FromSource(source.BrandCode, source.Description, source.BrandName, source.DosageForm, source.Manufacturer, batchId);
                    AddIngredients(medicine, source, ingredientByName);
                    db.Medicines.Add(medicine);
                }
                await SaveChunkAsync(ingredients, token);
            }

            foreach (var chunk in toUpdate.Chunk(ChunkSize))
            {
                var ids = chunk.Select(c => c.Id).ToList();
                var medicines = await db.Medicines.Include(m => m.Ingredients).Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, token);
                foreach (var (id, source) in chunk)
                {
                    var medicine = medicines[id];
                    medicine.UpdateFromSource(source.Description, source.BrandName, source.DosageForm, source.Manufacturer, batchId,
                        source.Ingredients.Select(i => (ingredientByName[IngredientNames.Canonicalize(i.Name)], i.Strength)).ToList());
                }
                await SaveChunkAsync(ingredients, token);
            }

            foreach (var chunk in missingIds.Concat(demoIds).Chunk(ChunkSize))
            {
                var medicines = await db.Medicines.Where(m => chunk.Contains(m.Id)).ToListAsync(token);
                medicines.ForEach(m => m.Withdraw());
                await SaveChunkAsync(ingredients, token);
            }

            audit.Record("Reference.NrcesImported", nameof(ImportBatch), batchId,
                $"{packageName}: {toAdd.Count} added, {toUpdate.Count} updated, {unchanged} unchanged, {missingIds.Count} withdrawn as no longer listed, " +
                $"{demoIds.Count} non-NRCeS reference medicines withdrawn, {package.RejectedRows} source rows rejected.");
            await db.SaveChangesAsync(token);
        }, cancellationToken);

        return result with { BatchId = batchId };
    }

    private static void AddIngredients(Medicine medicine, NrcesMedicine source, Dictionary<string, Ingredient> ingredientByName)
    {
        foreach (var line in source.Ingredients)
            medicine.AddIngredient(ingredientByName[IngredientNames.Canonicalize(line.Name)], line.Strength);
    }

    // Saves and forgets the chunk, keeping only the shared ingredients tracked so new medicines link to them.
    private async Task SaveChunkAsync(List<Ingredient> ingredients, CancellationToken cancellationToken)
    {
        await db.SaveChangesAsync(cancellationToken);
        db.ClearChangeTracker();
        db.Ingredients.AttachRange(ingredients);
    }

    private static string Signature(IEnumerable<Composition.Line> lines) =>
        string.Join("|", lines.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).Select(l => $"{l.Name.ToUpperInvariant()}:{l.Strength}"));
}
