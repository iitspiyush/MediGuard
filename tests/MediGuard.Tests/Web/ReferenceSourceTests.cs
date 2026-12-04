using System.Net;
using MediGuard.Application.Catalogue.Nrces;
using MediGuard.Domain;
using MediGuard.Infrastructure.Persistence;
using MediGuard.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MediGuard.Tests.Web;

/// <summary>Imported reference medicines show where they came from, with the licence attribution.</summary>
public class ReferenceSourceTests(MediGuardWebFactory factory) : IClassFixture<MediGuardWebFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_imported_medicine_shows_its_NRCeS_identifier_source_text_and_attribution()
    {
        var id = await AddNrcesMedicineAsync();
        var client = await factory.SignInAsync(MediGuardWebFactory.AcmeScreener);

        var details = WebUtility.HtmlDecode(await client.GetStringAsync($"/Catalogue/Details/{id}", _ct));
        Assert.Contains("NRCeS brand identifier", details);
        Assert.Contains("2318771000189105", details);
        Assert.Contains("Ceftrivin SB 1 g/vial + 500 mg/vial powder for solution for injection", details);
        Assert.Contains("Common Drug Codes for India", details);
        Assert.Contains("https://creativecommons.org/licenses/by/4.0/", details);

        var list = WebUtility.HtmlDecode(await client.GetStringAsync("/Catalogue?scope=Reference&search=Ceftrivin", _ct));
        Assert.Contains("Ceftrivin SB 1 g/vial + 500 mg/vial powder for solution for injection", list);
        Assert.Contains("Common Drug Codes for India", list);
    }

    [Fact]
    public async Task Medicines_entered_in_MediGuard_show_no_NRCeS_attribution()
    {
        var client = await factory.SignInAsync(MediGuardWebFactory.AcmeScreener);

        var list = await client.GetStringAsync("/Catalogue?scope=Reference&search=Dolo", _ct);

        Assert.Contains("Dolo 650", list);
        Assert.DoesNotContain("Common Drug Codes for India", list);
    }

    private async Task<int> AddNrcesMedicineAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MediGuardDbContext>();

        var existing = await db.Medicines.SingleOrDefaultAsync(m => m.SourceCode == "2318771000189105", _ct);
        if (existing is not null)
            return existing.Id;

        var adminId = await db.Users.Where(u => u.Email == MediGuardWebFactory.AdminEmail).Select(u => u.Id).SingleAsync(_ct);
        var batch = new ImportBatch(NrcesPackageReader.SourceName, "CommonDrugCodesForIndia_FlatFilePackage", null, adminId);
        db.ImportBatches.Add(batch);
        await db.SaveChangesAsync(_ct);

        var medicine = Medicine.FromSource("2318771000189105", "Ceftrivin SB 1 g/vial + 500 mg/vial powder for solution for injection",
            "Ceftrivin SB", "Powder for solution for injection", "Vintek Pharmaceuticals", batch.Id);
        medicine.AddIngredient(new Ingredient("Ceftriaxone Sodium"), "1 g");
        db.Medicines.Add(medicine);
        await db.SaveChangesAsync(_ct);
        return medicine.Id;
    }
}
