using MediGuard.Application;
using MediGuard.Application.Screening;
using MediGuard.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Tests.Application;

public class ScreeningServiceTests : IDisposable
{
    private readonly ServiceHarness _harness = new();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public ScreeningServiceTests()
    {
        _harness.ImportAsync(_harness.Admin,
            "BrandName,Ingredients,DosageForm\n" +
            "Losar 50,Losartan 50 mg,Tablet\n" +
            "Losacar 50,Losartan 50 mg,Tablet\n" +
            "Amlong 5,Amlodipine 5 mg,Tablet\n" +
            "Dolo 650,Paracetamol 650 mg,Tablet\n").GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Screening_produces_a_ranked_explained_report()
    {
        var id = await _harness.Screening(_harness.Acme).ScreenAsync(
            new ScreeningInput("Losarin 25 Tablet", ["Valsartan"], "Tablet", "25 mg", "Launch candidate A"), _ct);

        var report = await _harness.Screening(_harness.Acme).GetReportAsync(id, _ct);

        Assert.NotNull(report);
        Assert.Equal("LOSARIN", report.NormalizedName);
        Assert.Equal(4, report.ComparedCount);
        Assert.Equal("Asha (Acme)", report.RequestedBy);
        Assert.Equal(["Losar 50", "Losacar 50"], report.Matches.Select(m => m.BrandName));
        Assert.Equal([1, 2], report.Matches.Select(m => m.Rank));
        Assert.Equal("Losartan 50 mg", report.Matches[0].Composition);
        Assert.Contains(report.Matches[0].Reasons, r => r.Contains("No active ingredients in common"));

        var history = await _harness.Screening(_harness.Acme).ListAsync(_ct);
        Assert.Equal(2, Assert.Single(history).MatchCount);

        await using var context = _harness.Context(_harness.Admin);
        var audit = Assert.Single(await context.AuditEntries.Where(a => a.Action == "Screening.Created").ToListAsync(_ct));
        Assert.Equal(id.ToString(), audit.EntityId);
        Assert.Equal(_harness.Acme.OrganisationId, audit.OrganisationId);
    }

    [Fact]
    public async Task Another_company_cannot_see_the_screening()
    {
        var id = await _harness.Screening(_harness.Acme).ScreenAsync(new ScreeningInput("Losarin", [], null, null, null), _ct);

        Assert.Null(await _harness.Screening(_harness.Zenith).GetReportAsync(id, _ct));
        Assert.Empty(await _harness.Screening(_harness.Zenith).ListAsync(_ct));
    }

    [Fact]
    public async Task Hospitals_cannot_submit_brand_screenings()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _harness.Screening(_harness.City).ScreenAsync(new ScreeningInput("Losarin", [], null, null, null), _ct));
    }

    [Theory]
    [InlineData("")]
    [InlineData("500 mg")]
    public async Task A_name_with_nothing_to_compare_is_rejected(string name)
    {
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _harness.Screening(_harness.Acme).ScreenAsync(new ScreeningInput(name, [], null, null, null), _ct));
    }

    [Fact]
    public async Task A_screening_with_no_similar_names_has_an_empty_report()
    {
        var id = await _harness.Screening(_harness.Acme).ScreenAsync(new ScreeningInput("Quixotrem", [], null, null, null), _ct);

        var report = await _harness.Screening(_harness.Acme).GetReportAsync(id, _ct);

        Assert.Empty(report!.Matches);
        Assert.Equal(4, report.ComparedCount);
    }

    public void Dispose() => _harness.Dispose();
}
