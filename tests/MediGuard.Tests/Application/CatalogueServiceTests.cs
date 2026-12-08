using MediGuard.Application;
using MediGuard.Application.Catalogue;
using MediGuard.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Tests.Application;

public class CatalogueServiceTests : IDisposable
{
    private readonly ServiceHarness _harness = new();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Administrator_import_fills_the_reference_catalogue_with_provenance()
    {
        var summary = await _harness.ImportAsync(_harness.Admin,
            "BrandName,Ingredients,DosageForm\n" +
            "Dolo 650,Paracetamol 650 mg,Tablet\n" +
            "Calpol 500,PARACETAMOL 500 mg,Tablet\n" +
            "Dolo 650,Paracetamol 650 mg,Tablet\n" +
            ",Paracetamol,Tablet\n", "cdsco-sample.csv");

        Assert.Equal(2, summary.ImportedCount);
        Assert.Equal(2, summary.RejectedCount);
        Assert.Contains(summary.Problems, p => p.StartsWith("Line 4: Dolo 650 (Tablet) is already"));

        var page = await _harness.Catalogue(_harness.Acme).SearchAsync(CatalogueScope.Reference, null, 1, 20, _ct);
        Assert.Equal(["Calpol 500", "Dolo 650"], page.Items.Select(m => m.BrandName));

        var details = await _harness.Catalogue(_harness.Acme).GetAsync(page.Items[1].Id, _ct);
        Assert.Equal("cdsco-sample.csv", details!.Provenance!.FileName);
        Assert.True(details.IsReference);

        await using var context = _harness.Context(_harness.Admin);
        Assert.Equal("Paracetamol", Assert.Single(await context.Ingredients.ToListAsync(_ct)).Name);
        Assert.Single(await context.AuditEntries.Where(a => a.Action == "Catalogue.Imported").ToListAsync(_ct));
    }

    [Fact]
    public async Task The_active_count_leaves_out_withdrawn_medicines()
    {
        await _harness.ImportAsync(_harness.Admin, "BrandName,Ingredients\nDolo 650,Paracetamol 650 mg\nCalpol 500,Paracetamol 500 mg\n");
        var page = await _harness.Catalogue(_harness.Admin).SearchAsync(CatalogueScope.Reference, null, 1, 20, _ct);
        Assert.True(await _harness.Catalogue(_harness.Admin).SetWithdrawnAsync(page.Items[0].Id, true, _ct));

        Assert.Equal(1, await _harness.Catalogue(_harness.Acme).CountActiveAsync(CatalogueScope.Reference, _ct));
        Assert.Equal(2, (await _harness.Catalogue(_harness.Acme).SearchAsync(CatalogueScope.Reference, null, 1, 20, _ct)).TotalCount);
    }

    [Fact]
    public async Task A_hospital_catalogue_is_private_to_that_hospital()
    {
        await _harness.ImportAsync(_harness.City, "BrandName,Ingredients\nLosar 50,Losartan 50 mg\n");

        var own = await _harness.Catalogue(_harness.City).SearchAsync(CatalogueScope.Organisation, null, 1, 20, _ct);
        var otherHospital = await _harness.Catalogue(_harness.District).SearchAsync(CatalogueScope.Organisation, null, 1, 20, _ct);
        var reference = await _harness.Catalogue(_harness.Acme).SearchAsync(CatalogueScope.Reference, null, 1, 20, _ct);

        Assert.Equal("Losar 50", Assert.Single(own.Items).BrandName);
        Assert.Empty(otherHospital.Items);
        Assert.Empty(reference.Items);
        Assert.Null(await _harness.Catalogue(_harness.District).GetAsync(own.Items[0].Id, _ct));
    }

    [Fact]
    public async Task Pharmacist_can_add_a_medicine_and_duplicates_are_refused()
    {
        var input = new NewMedicine("Pan-D", "Capsule", "Alkem", [new("pantoprazole", "40 mg"), new("Domperidone", "30 mg")]);

        var id = await _harness.Catalogue(_harness.City).AddMedicineAsync(input, _ct);
        var details = await _harness.Catalogue(_harness.City).GetAsync(id, _ct);

        Assert.Equal(["Domperidone", "Pantoprazole"], details!.Ingredients.Select(i => i.Name));
        await Assert.ThrowsAsync<RequestValidationException>(() => _harness.Catalogue(_harness.City).AddMedicineAsync(input, _ct));
    }

    [Fact]
    public async Task A_medicine_needs_at_least_one_ingredient()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _harness.Catalogue(_harness.City).AddMedicineAsync(new NewMedicine("Pan", null, null, []), _ct));
    }

    [Fact]
    public async Task Pharmaceutical_companies_cannot_edit_catalogues()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _harness.ImportAsync(_harness.Acme, "BrandName,Ingredients\nDolo,Paracetamol\n"));
    }

    [Fact]
    public async Task Search_matches_brand_names_and_ingredients()
    {
        await _harness.ImportAsync(_harness.Admin,
            "BrandName,Ingredients\nDolo 650,Paracetamol\nTelma 40,Telmisartan\nTelmikind,Telmisartan\n");

        var byName = await _harness.Catalogue(_harness.Admin).SearchAsync(CatalogueScope.Reference, "Dolo", 1, 20, _ct);
        var byIngredient = await _harness.Catalogue(_harness.Admin).SearchAsync(CatalogueScope.Reference, "Telmisartan", 1, 1, _ct);

        Assert.Equal("Dolo 650", Assert.Single(byName.Items).BrandName);
        Assert.Equal(2, byIngredient.TotalCount);
        Assert.Equal(2, byIngredient.TotalPages);
    }

    public void Dispose() => _harness.Dispose();
}
