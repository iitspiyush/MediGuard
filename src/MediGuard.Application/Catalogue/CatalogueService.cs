using MediGuard.Application.Auditing;
using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application.Catalogue;

public enum CatalogueScope
{
    /// <summary>The shared reference catalogue that proposed brand names are screened against.</summary>
    Reference,

    /// <summary>The caller's own organisation catalogue (a hospital formulary).</summary>
    Organisation
}

public sealed record MedicineSummary(
    int Id, string BrandName, string? DosageForm, string Composition, string? Manufacturer, bool IsReference, bool IsWithdrawn,
    string? SourceDescription = null);

public sealed record MedicineDetails(
    int Id,
    string BrandName,
    string? DosageForm,
    string? Manufacturer,
    IReadOnlyList<Composition.Line> Ingredients,
    bool IsReference,
    DateTime CreatedAt,
    DateTime? WithdrawnAt,
    ImportProvenance? Provenance,
    string? SourceCode = null,
    string? SourceDescription = null);

public sealed record ImportProvenance(int BatchId, string SourceName, string FileName, DateTime ImportedAt);

public sealed record NewMedicine(string BrandName, string? DosageForm, string? Manufacturer, IReadOnlyList<Composition.Line> Ingredients);

public sealed record ImportSummary(
    int BatchId, string SourceName, string FileName, DateTime ImportedAt, int ImportedCount, int RejectedCount, IReadOnlyList<string> Problems);

public class CatalogueService(IApplicationDbContext db, ICurrentUser currentUser, AuditLog audit)
{
    public const int MaxPageSize = 100;

    public async Task<PagedResult<MedicineSummary>> SearchAsync(
        CatalogueScope scope, string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = InScope(scope);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(m => m.BrandName.Contains(term) || m.Ingredients.Any(i => i.Ingredient!.Name.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(m => m.BrandName)
            .ThenBy(m => m.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new
            {
                m.Id,
                m.BrandName,
                m.DosageForm,
                m.Manufacturer,
                m.OrganisationId,
                m.WithdrawnAt,
                m.SourceDescription,
                Lines = m.Ingredients.Select(i => new Composition.Line(i.Ingredient!.Name, i.Strength)).ToList()
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(m => new MedicineSummary(
                m.Id, m.BrandName, m.DosageForm, Composition.Describe(m.Lines), m.Manufacturer, m.OrganisationId is null, m.WithdrawnAt is not null,
                m.SourceDescription))
            .ToList();

        return new PagedResult<MedicineSummary>(items, page, pageSize, total);
    }

    /// <summary>Null when the medicine does not exist or belongs to another organisation.</summary>
    public async Task<MedicineDetails?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var medicine = await db.Medicines
            .AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new
            {
                m.Id,
                m.BrandName,
                m.DosageForm,
                m.Manufacturer,
                m.OrganisationId,
                m.CreatedAt,
                m.WithdrawnAt,
                m.ImportBatchId,
                m.SourceCode,
                m.SourceDescription,
                Lines = m.Ingredients.Select(i => new Composition.Line(i.Ingredient!.Name, i.Strength)).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (medicine is null)
            return null;

        var provenance = medicine.ImportBatchId is int batchId
            ? await db.ImportBatches
                .Where(b => b.Id == batchId)
                .Select(b => new ImportProvenance(b.Id, b.SourceName, b.FileName, b.ImportedAt))
                .SingleOrDefaultAsync(cancellationToken)
            : null;

        return new MedicineDetails(
            medicine.Id, medicine.BrandName, medicine.DosageForm, medicine.Manufacturer,
            medicine.Lines.OrderBy(l => l.Name).ToList(), medicine.OrganisationId is null, medicine.CreatedAt, medicine.WithdrawnAt, provenance,
            medicine.SourceCode, medicine.SourceDescription);
    }

    public async Task<int> AddMedicineAsync(NewMedicine input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var organisationId = await TargetOrganisationAsync(cancellationToken);

        var error = ValidateIngredients(input.Ingredients);
        if (error is not null)
            throw new RequestValidationException(error);

        if (await FindDuplicateAsync(organisationId, input.BrandName, input.DosageForm, cancellationToken) is { } existing)
        {
            throw new RequestValidationException(existing.WithdrawnAt is null
                ? $"{input.BrandName.Trim()} ({input.DosageForm ?? "no dosage form"}) is already in this catalogue."
                : $"{input.BrandName.Trim()} ({input.DosageForm ?? "no dosage form"}) is in this catalogue but withdrawn; restore it instead.");
        }

        var ingredients = await ResolveIngredientsAsync(input.Ingredients.Select(i => i.Name), cancellationToken);
        var medicine = BuildMedicine(input.BrandName, input.DosageForm, input.Manufacturer, input.Ingredients, ingredients, organisationId, null);

        await SaveCatalogueChangeAsync(async token =>
        {
            db.Medicines.Add(medicine);
            await db.SaveChangesAsync(token);
            audit.Record("Medicine.Added", nameof(Medicine), medicine.Id, $"{medicine.BrandName} added to the {ScopeName(organisationId)} catalogue.");
            await db.SaveChangesAsync(token);
        }, cancellationToken);

        return medicine.Id;
    }

    /// <summary>
    /// Withdraws a medicine from (or restores it to) the caller's editable catalogue.
    /// Returns false when it does not exist or is not in a catalogue the caller can edit.
    /// </summary>
    public async Task<bool> SetWithdrawnAsync(int id, bool withdrawn, CancellationToken cancellationToken = default)
    {
        var organisationId = await TargetOrganisationAsync(cancellationToken);
        var medicine = await db.Medicines.SingleOrDefaultAsync(m => m.Id == id && m.OrganisationId == organisationId, cancellationToken);
        if (medicine is null)
            return false;

        if (withdrawn == medicine.WithdrawnAt is not null)
            return true;

        if (withdrawn)
            medicine.Withdraw();
        else
            medicine.Restore();

        audit.Record(withdrawn ? "Medicine.Withdrawn" : "Medicine.Restored", nameof(Medicine), medicine.Id,
            $"{medicine.BrandName} {(withdrawn ? "withdrawn from" : "restored to")} the {ScopeName(organisationId)} catalogue.");
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Imports a catalogue CSV into the caller's catalogue (or the reference catalogue for
    /// administrators). Valid rows are imported; invalid or duplicate rows are reported.
    /// </summary>
    public async Task<ImportSummary> ImportCsvAsync(Stream csv, string fileName, string sourceName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(csv);
        var organisationId = await TargetOrganisationAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(sourceName))
            throw new RequestValidationException("Describe where the data comes from (the source name).");

        using var reader = new StreamReader(csv);
        var parsed = await CatalogueCsvParser.ParseAsync(reader, cancellationToken);
        var problems = parsed.Problems.ToList();

        // A file that cannot be read at all (empty, wrong header) is rejected rather than
        // recorded as an import batch of nothing.
        var fileProblem = problems.FirstOrDefault(p => !p.StartsWith("Line ", StringComparison.Ordinal) && !p.StartsWith("Only the first", StringComparison.Ordinal));
        if (parsed.Rows.Count == 0 && fileProblem is not null)
            throw new RequestValidationException(fileProblem);

        // Skip rows already in the catalogue or repeated within the file.
        var existing = await InScope(organisationId is null ? CatalogueScope.Reference : CatalogueScope.Organisation)
            .Select(m => new { m.BrandName, m.DosageForm })
            .ToListAsync(cancellationToken);
        var seen = existing.Select(m => CatalogueKey(m.BrandName, m.DosageForm)).ToHashSet();

        var rowsToImport = new List<CatalogueRow>();
        foreach (var row in parsed.Rows)
        {
            if (seen.Add(CatalogueKey(row.BrandName, row.DosageForm)))
                rowsToImport.Add(row);
            else
                problems.Add($"Line {row.LineNumber}: {row.BrandName} ({row.DosageForm ?? "no dosage form"}) is already in the catalogue.");
        }

        var ingredients = await ResolveIngredientsAsync(rowsToImport.SelectMany(r => r.Ingredients).Select(i => i.Name), cancellationToken);
        var batch = new ImportBatch(sourceName, Path.GetFileName(fileName), organisationId, currentUser.UserId!);
        var rejectedCount = parsed.Rows.Count - rowsToImport.Count + parsed.Problems.Count(p => p.StartsWith("Line ", StringComparison.Ordinal));

        await SaveCatalogueChangeAsync(async token =>
        {
            db.ImportBatches.Add(batch);
            await db.SaveChangesAsync(token);

            foreach (var row in rowsToImport)
                db.Medicines.Add(BuildMedicine(row.BrandName, row.DosageForm, row.Manufacturer, row.Ingredients, ingredients, organisationId, batch.Id));

            batch.RecordOutcome(rowsToImport.Count, problems, rejectedCount);
            audit.Record("Catalogue.Imported", nameof(ImportBatch), batch.Id,
                $"{rowsToImport.Count} medicines imported from {batch.FileName} ({batch.SourceName}); {rejectedCount} rejected.");
            await db.SaveChangesAsync(token);
        }, cancellationToken);

        return new ImportSummary(batch.Id, batch.SourceName, batch.FileName, batch.ImportedAt, rowsToImport.Count, rejectedCount, problems);
    }

    public async Task<IReadOnlyList<ImportSummary>> ListImportsAsync(CancellationToken cancellationToken = default)
    {
        var organisationId = currentUser.IsInRole(Roles.Administrator) ? null : currentUser.OrganisationId;

        var batches = await db.ImportBatches
            .AsNoTracking()
            .Where(b => b.OrganisationId == organisationId)
            .OrderByDescending(b => b.ImportedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        return batches
            .Select(b => new ImportSummary(b.Id, b.SourceName, b.FileName, b.ImportedAt, b.ImportedCount, b.RejectedCount, b.Problems))
            .ToList();
    }

    private IQueryable<Medicine> InScope(CatalogueScope scope) => scope switch
    {
        CatalogueScope.Reference => db.Medicines.AsNoTracking().Where(m => m.OrganisationId == null),
        // A caller without an organisation has no private catalogue.
        _ => currentUser.OrganisationId is int id
            ? db.Medicines.AsNoTracking().Where(m => m.OrganisationId == id)
            : db.Medicines.AsNoTracking().Where(_ => false)
    };

    /// <summary>
    /// Administrators maintain the reference catalogue; hospital pharmacists maintain their
    /// own. Pharmaceutical companies screen against the reference catalogue but do not edit it.
    /// </summary>
    private async Task<int?> TargetOrganisationAsync(CancellationToken cancellationToken)
    {
        if (currentUser.IsInRole(Roles.Administrator))
            return null;

        return await OrganisationAccess.RequireAsync(db, currentUser, OrganisationType.Hospital, cancellationToken);
    }

    private async Task<(string BrandName, DateTime? WithdrawnAt)?> FindDuplicateAsync(
        int? organisationId, string brandName, string? dosageForm, CancellationToken cancellationToken)
    {
        var key = CatalogueKey(brandName, dosageForm);
        var sameName = await InScope(organisationId is null ? CatalogueScope.Reference : CatalogueScope.Organisation)
            .Where(m => m.BrandName == brandName.Trim())
            .Select(m => new { m.BrandName, m.DosageForm, m.WithdrawnAt })
            .ToListAsync(cancellationToken);

        return sameName
            .Where(m => CatalogueKey(m.BrandName, m.DosageForm) == key)
            .Select(m => ((string, DateTime?)?)(m.BrandName, m.WithdrawnAt))
            .FirstOrDefault();
    }

    // The duplicate checks above cannot see a concurrent request that is adding the same
    // product or ingredient; the unique indexes catch that, and the caller is told to retry.
    private async Task SaveCatalogueChangeAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        try
        {
            await db.ExecuteInTransactionAsync(work, cancellationToken);
        }
        catch (DbUpdateException ex) when (db.IsUniqueConstraintViolation(ex))
        {
            throw new ConcurrencyConflictException(
                "The catalogue was changed by another request at the same time (for example a duplicate entry). Nothing was saved; check the catalogue and try again.");
        }
    }

    /// <summary>Finds existing ingredients by canonical name and creates the missing ones.</summary>
    private async Task<Dictionary<string, Ingredient>> ResolveIngredientsAsync(IEnumerable<string> names, CancellationToken cancellationToken)
    {
        var canonicalNames = names.Select(IngredientNames.Canonicalize).Distinct().ToList();

        var found = await db.Ingredients
            .Where(i => canonicalNames.Contains(i.Name))
            .ToDictionaryAsync(i => i.Name, cancellationToken);

        foreach (var name in canonicalNames.Where(n => !found.ContainsKey(n)))
            found[name] = new Ingredient(name);

        return found;
    }

    private static Medicine BuildMedicine(
        string brandName, string? dosageForm, string? manufacturer, IEnumerable<Composition.Line> lines,
        IReadOnlyDictionary<string, Ingredient> ingredients, int? organisationId, int? importBatchId)
    {
        var medicine = new Medicine(brandName, dosageForm, manufacturer, organisationId, importBatchId);
        foreach (var line in lines)
            medicine.AddIngredient(ingredients[IngredientNames.Canonicalize(line.Name)], line.Strength);
        return medicine;
    }

    private static string? ValidateIngredients(IReadOnlyList<Composition.Line> ingredients)
    {
        var names = ingredients.Where(i => !string.IsNullOrWhiteSpace(i.Name)).Select(i => IngredientNames.Canonicalize(i.Name)).ToList();
        if (names.Count == 0)
            return "Add at least one active ingredient.";
        if (names.Count != ingredients.Count)
            return "Every ingredient line needs a name.";
        if (names.Distinct().Count() != names.Count)
            return "The same ingredient is listed twice.";
        return null;
    }

    private static string CatalogueKey(string brandName, string? dosageForm) =>
        $"{brandName.Trim().ToUpperInvariant()}|{dosageForm?.Trim().ToUpperInvariant()}";

    private static string ScopeName(int? organisationId) => organisationId is null ? "reference" : "organisation";
}
