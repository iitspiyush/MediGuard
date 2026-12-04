using System.Text;
using MediGuard.Application;
using MediGuard.Application.Catalogue;
using MediGuard.Application.Catalogue.Nrces;
using MediGuard.Application.Screening;
using MediGuard.Tests.Support;
using MediGuard.Web.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Tests.Application;

/// <summary>
/// The NRCeS package reader and import, on a small package written in the source's own layout:
/// tab-separated with trailing tabs, LF line endings in BrandMaster and CRLF elsewhere.
/// </summary>
public class NrcesImportTests : IDisposable
{
    private readonly ServiceHarness _harness = new();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;
    private readonly string _folder = Directory.CreateTempSubdirectory("nrces-test-").FullName;

    private const string BrandHeader = "Identifier\tBrand Name\tProduct Identifier\tSupplier Identifier\tGeneric Identifier\tLicense Number\tLicense Status\tExcipient\tlast_updated_on";

    private static readonly string[] Brands =
    [
        "1001\tPantocid 40 mg gastro-resistant oral tablet\t501\t901\t701\t\tUNKNOWN\t\t20240418\t",
        "1002\tPantocid 20 mg gastro-resistant oral tablet\t501\t901\t702\t\tUNKNOWN\t\t20240418\t",
        "1003\tRexonac MR 325 mg + 250 mg + 100 mg oral tablet\t502\t902\t703\t\tUNKNOWN\t\t20250101\t",
        "1004\tPiptaz 4 g/vial + 500 mg/vial powder for solution for injection\t503\t902\t704\t\tUNKNOWN\t\t20250101\t",
        // The source's own oddities: no generic, a generic that does not exist, a short row.
        "1005\tCovaxin vaccine\t504\t903\t\t\tUNKNOWN\t\t\t\t\t\t\t\t",
        "1006\tTavegyl 1 mg oral tablet\t505\t903\t799\t\tUNKNOWN\t\t20240101\t",
        "1007\tMannitol 200 mg/mL solution for injection\t506\t901\t705\t\tUNKNOWN",
    ];

    public NrcesImportTests()
    {
        Write("BrandMaster.txt", "\n", [BrandHeader, .. Brands]);
        Write("ProductMaster.txt", "\r\n", ["Identifier\tProduct Name", "501\tPantocid\t", "502\tRexonac  MR\t", "503\tPiptaz\t", "504\tCovaxin\t", "505\tTavegyl\t", "506\tMannitol"]);
        Write("SupplierMaster.txt", "\r\n", ["Identifier\tSupplier Name\tCountry", "901\tSun Pharmaceutical Industries Limited\tIndia\t", "902\tRexion Healthcare\t\t", "903\tBharat Biotech\t\t"]);
        Write("SubstanceMaster.txt", "\r\n", [
            "Identifier\tSubstance Name\tCAS Number\tUNII\tSubstance Description\tMolecular Weight\tToxicity\tSMILE\tInChI\tIUPAC Name\tMolecular Formula\tlast_updated_on",
            "301\tPantoprazole sodium\t\t\t\t\t\t\t\t\t\t20200101\t", "302\tAceclofenac\t\t\t\t\t\t\t\t\t\t20200101\t",
            "303\tAcetaminophen\t\t\t\t\t\t\t\t\t\t20200101\t", "304\tChlorzoxazone\t\t\t\t\t\t\t\t\t\t20200101\t",
            "305\tPiperacillin sodium\t\t\t\t\t\t\t\t\t\t20200101\t", "306\tTazobactam sodium\t\t\t\t\t\t\t\t\t\t20200101\t",
            "307\tMannitol\t\t\t\t\t\t\t\t\t\t20200101\t"]);
        Write("GenericMaster.txt", "\r\n", [
            "Identifier\tGeneric Name\tSubstance Identifier\tRoute of Administration\tDose Form\tTherapeutic Role\tIndication\tContra Indication\tInteraction with Drugs\tClassification of Drugs\tSource/ Regulatory\tlast_updated_on",
            "701\tPantoprazole (as pantoprazole sodium) 40 mg gastro-resistant oral tablet\t301\t26643006\t385059007\t\t\t\t\t\t\t20200101\t",
            "702\tPantoprazole (as pantoprazole sodium) 20 mg gastro-resistant oral tablet\t301\t26643006\t385059007\t\t\t\t\t\t\t20200101\t",
            // Substances listed in a different order from the generic name, as in the real package.
            "703\tAceclofenac 100 mg and acetaminophen 325 mg and chlorzoxazone 250 mg oral tablet\t303+304+302\t26643006\t421026006\t\t\t\t\t\t\t20200101\t",
            "704\tPiperacillin (as piperacillin sodium) 4 g and tazobactam (as tazobactam sodium) 500 mg powder for solution for injection vial\t306+305\t47625008\t385223009\t\t\t\t\t\t\t20200101\t",
            // No strength written in the generic name: the one-ingredient fallback reads it from the brand.
            "705\tMannitol solution for injection\t307\t47625008\t385219001\t\t\t\t\t\t\t\t"]);
        Write("DrugFormMaster.txt", "\r\n", ["Id\tDose Form", "385059007\tGastro-resistant oral tablet", "421026006\tOral tablet",
            "385223009\tPowder for solution for injection", "385219001\tSolution for injection\t"]);
    }

    [Fact]
    public void The_reader_maps_product_names_coded_forms_suppliers_and_per_ingredient_strengths()
    {
        var package = NrcesPackageReader.Read(_folder);

        Assert.Equal(7, package.BrandRows);
        Assert.Equal(0, package.RejectedRows);

        var pantocid = package.Medicines.Single(m => m.BrandCode == "1001");
        Assert.Equal("Pantocid", pantocid.BrandName);
        Assert.Equal("Pantocid 40 mg gastro-resistant oral tablet", pantocid.Description);
        Assert.Equal("Gastro-resistant oral tablet", pantocid.DosageForm);
        Assert.Equal("Sun Pharmaceutical Industries Limited", pantocid.Manufacturer);
        Assert.Equal([("Pantoprazole sodium", "40 mg")], pantocid.Ingredients.Select(i => (i.Name, i.Strength)));

        // Strengths follow the generic name, not the order of the brand's "325 mg + 250 mg + 100 mg".
        var rexonac = package.Medicines.Single(m => m.BrandCode == "1003");
        Assert.Equal("Rexonac MR", rexonac.BrandName);
        Assert.Equal(
            [("Acetaminophen", "325 mg"), ("Chlorzoxazone", "250 mg"), ("Aceclofenac", "100 mg")],
            rexonac.Ingredients.Select(i => (i.Name, i.Strength)));

        var piptaz = package.Medicines.Single(m => m.BrandCode == "1004");
        Assert.Equal([("Tazobactam sodium", "500 mg"), ("Piperacillin sodium", "4 g")], piptaz.Ingredients.Select(i => (i.Name, i.Strength)));

        Assert.Equal("200 mg/mL", Assert.Single(package.Medicines.Single(m => m.BrandCode == "1007").Ingredients).Strength);
    }

    [Fact]
    public void Brands_with_a_missing_generic_are_kept_by_name_and_reported()
    {
        var package = NrcesPackageReader.Read(_folder);

        var covaxin = package.Medicines.Single(m => m.BrandCode == "1005");
        Assert.Empty(covaxin.Ingredients);
        Assert.Null(covaxin.DosageForm);
        var tavegyl = package.Medicines.Single(m => m.BrandCode == "1006");
        Assert.Empty(tavegyl.Ingredients);
        Assert.Equal("Oral tablet", tavegyl.DosageForm); // read from the end of the brand text

        Assert.Contains(package.Problems, p => p.StartsWith("Brands without a generic have no ingredients: 1.") && p.Contains("Covaxin"));
        Assert.Contains(package.Problems, p => p.StartsWith("Brands whose generic is missing from GenericMaster have no ingredients: 1.") && p.Contains("799"));
    }

    [Fact]
    public void A_package_with_a_missing_file_or_column_is_refused()
    {
        File.Delete(Path.Combine(_folder, "SupplierMaster.txt"));
        Assert.Contains("SupplierMaster.txt is missing", Assert.Throws<RequestValidationException>(() => NrcesPackageReader.Read(_folder)).Message);

        Write("SupplierMaster.txt", "\r\n", ["Identifier\tName", "901\tSun"]);
        Assert.Contains("no Supplier Name column", Assert.Throws<RequestValidationException>(() => NrcesPackageReader.Read(_folder)).Message);
    }

    [Fact]
    public async Task A_dry_run_reports_the_changes_without_writing_anything()
    {
        await _harness.ImportAsync(_harness.Admin, "BrandName,Ingredients,DosageForm\nDolo 650,Paracetamol 650 mg,Tablet\n");

        var result = await _harness.NrcesImport(_harness.Admin).ImportAsync(NrcesPackageReader.Read(_folder), "package", dryRun: true, _ct);

        Assert.True(result.DryRun);
        Assert.Null(result.BatchId);
        Assert.Equal(7, result.Added);
        Assert.Equal(1, result.DemoWithdrawn);

        await using var context = _harness.Context(_harness.Admin);
        Assert.Equal(1, await context.Medicines.CountAsync(_ct));
        Assert.Null((await context.Medicines.SingleAsync(_ct)).WithdrawnAt);
        Assert.False(await context.AuditEntries.AnyAsync(a => a.Action == "Reference.NrcesImported", _ct));
    }

    [Fact]
    public async Task Importing_replaces_the_demo_reference_entries_and_keeps_everything_else()
    {
        await _harness.ImportAsync(_harness.Admin, "BrandName,Ingredients,DosageForm\nPantosec,Pantoprazole 40 mg,Tablet\n");
        await _harness.ImportAsync(_harness.City, "BrandName,Ingredients\nPan 40,Pantoprazole 40 mg\n");
        var screeningId = await _harness.Screening(_harness.Acme).ScreenAsync(new ScreeningInput("Pantosek", [], null, null, null), _ct);

        var result = await _harness.NrcesImport(_harness.Admin).ImportAsync(NrcesPackageReader.Read(_folder), "CommonDrugCodesForIndia_FlatFilePackage", dryRun: false, _ct);

        Assert.Equal((7, 0, 1), (result.Added, result.Updated, result.DemoWithdrawn));

        await using var context = _harness.Context(_harness.Admin);
        var reference = await context.Medicines.Include(m => m.Ingredients).ThenInclude(i => i.Ingredient)
            .Where(m => m.OrganisationId == null).ToListAsync(_ct);

        // The demo entry is withdrawn, not deleted: the earlier screening still refers to it.
        var demo = reference.Single(m => m.SourceCode == null);
        Assert.NotNull(demo.WithdrawnAt);
        var screening = await _harness.Screening(_harness.Acme).GetReportAsync(screeningId, _ct);
        Assert.Equal("Pantosec", Assert.Single(screening!.Matches).BrandName);

        // Two strengths of one brand in one form are both kept, each traceable to NRCeS.
        var pantocid = reference.Where(m => m.BrandName == "Pantocid").OrderBy(m => m.SourceCode).ToList();
        Assert.Equal(["1001", "1002"], pantocid.Select(m => m.SourceCode));
        Assert.Equal("Pantocid 20 mg gastro-resistant oral tablet", pantocid[1].SourceDescription);
        Assert.Equal("20 mg", Assert.Single(pantocid[1].Ingredients).Strength);
        Assert.Equal("Pantoprazole Sodium", pantocid[1].Ingredients.Single().Ingredient!.Name);

        var batch = await context.ImportBatches.SingleAsync(b => b.SourceName == NrcesPackageReader.SourceName, _ct);
        Assert.Equal(7, batch.ImportedCount);
        Assert.All(reference.Where(m => m.SourceCode != null), m => Assert.Equal(batch.Id, m.ImportBatchId));
        Assert.Single(await context.AuditEntries.Where(a => a.Action == "Reference.NrcesImported").ToListAsync(_ct));

        // The hospital's own catalogue is untouched.
        var hospital = await _harness.Catalogue(_harness.City).SearchAsync(CatalogueScope.Organisation, null, 1, 20, _ct);
        Assert.Equal("Pan 40", Assert.Single(hospital.Items).BrandName);
        Assert.False(hospital.Items[0].IsWithdrawn);
    }

    [Fact]
    public async Task Re_running_with_a_newer_package_updates_changed_brands_and_withdraws_dropped_ones()
    {
        var importer = _harness.NrcesImport(_harness.Admin);
        await importer.ImportAsync(NrcesPackageReader.Read(_folder), "release-1", dryRun: false, _ct);

        // Release 2: Pantocid 20 is dropped and Rexonac MR changes supplier.
        Write("BrandMaster.txt", "\n", [BrandHeader, .. Brands.Where(b => !b.StartsWith("1002")).Select(b => b.StartsWith("1003") ? b.Replace("\t902\t703", "\t901\t703") : b)]);
        var result = await _harness.NrcesImport(_harness.Admin).ImportAsync(NrcesPackageReader.Read(_folder), "release-2", dryRun: false, _ct);

        Assert.Equal((0, 1, 5, 1), (result.Added, result.Updated, result.Unchanged, result.WithdrawnAsMissing));

        await using var context = _harness.Context(_harness.Admin);
        var rexonac = await context.Medicines.Include(m => m.Ingredients).SingleAsync(m => m.SourceCode == "1003", _ct);
        Assert.Equal("Sun Pharmaceutical Industries Limited", rexonac.Manufacturer);
        Assert.Equal(3, rexonac.Ingredients.Count);
        Assert.NotNull((await context.Medicines.SingleAsync(m => m.SourceCode == "1002", _ct)).WithdrawnAt);
        Assert.Equal(2, await context.ImportBatches.CountAsync(_ct));

        // A third run with the same package changes nothing.
        var again = await _harness.NrcesImport(_harness.Admin).ImportAsync(NrcesPackageReader.Read(_folder), "release-2", dryRun: true, _ct);
        Assert.Equal((0, 0, 6, 0), (again.Added, again.Updated, again.Unchanged, again.WithdrawnAsMissing));
    }

    [Fact]
    public async Task Only_a_platform_administrator_can_load_reference_data()
    {
        var package = NrcesPackageReader.Read(_folder);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _harness.NrcesImport(_harness.City).ImportAsync(package, "package", dryRun: false, _ct));
    }

    [Fact]
    public async Task Screening_compares_proposed_names_with_the_imported_product_names()
    {
        await _harness.NrcesImport(_harness.Admin).ImportAsync(NrcesPackageReader.Read(_folder), "package", dryRun: false, _ct);

        var id = await _harness.Screening(_harness.Acme).ScreenAsync(new ScreeningInput("Pantocide 40", [], null, null, null), _ct);
        var report = await _harness.Screening(_harness.Acme).GetReportAsync(id, _ct);

        // Both strengths are listed; the dose-form wording of the source text plays no part in the score.
        var pantocid = report!.Matches.Where(m => m.BrandName == "Pantocid").ToList();
        Assert.Equal(2, pantocid.Count);
        Assert.All(pantocid, m => Assert.True(m.Signals.Score >= 0.9, $"score {m.Signals.Score}"));
        Assert.Equal(["Pantoprazole Sodium"], pantocid[0].Ingredients);
    }

    [Theory]
    [InlineData(new[] { "import-nrces", "/data/nrces", "--dry-run" }, "/data/nrces", true, null)]
    [InlineData(new[] { "import-nrces", "/data/nrces", "--admin", "root@example.test" }, "/data/nrces", false, "root@example.test")]
    public void The_command_line_names_the_folder_and_options(string[] args, string folder, bool dryRun, string? admin)
    {
        Assert.Equal(new NrcesImportCommand(folder, dryRun, admin), NrcesImportCommand.Parse(args));
    }

    [Fact]
    public void Other_arguments_start_the_web_server_as_usual()
    {
        Assert.Null(NrcesImportCommand.Parse([]));
        Assert.Null(NrcesImportCommand.Parse(["--urls", "http://localhost:5000"]));
        Assert.Throws<ArgumentException>(() => NrcesImportCommand.Parse(["import-nrces"]));
    }

    private void Write(string fileName, string newLine, IEnumerable<string> lines) =>
        File.WriteAllText(Path.Combine(_folder, fileName), string.Join(newLine, lines) + newLine, new UTF8Encoding(false));

    public void Dispose()
    {
        _harness.Dispose();
        Directory.Delete(_folder, recursive: true);
    }
}
