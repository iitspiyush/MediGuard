using MediGuard.Application;
using MediGuard.Application.Reviews;
using MediGuard.Domain;
using MediGuard.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Tests.Application;

public class CatalogueReviewServiceTests : IDisposable
{
    private readonly ServiceHarness _harness = new();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public CatalogueReviewServiceTests()
    {
        _harness.ImportAsync(_harness.City,
            "BrandName,Ingredients,DosageForm\n" +
            "Taxim 1g,Cefotaxime 1 g,Injection\n" +
            "Taxim-O 200,Cefixime 200 mg,Tablet\n" +
            "Losar 50,Losartan 50 mg,Tablet\n" +
            "Amlong 5,Amlodipine 5 mg,Tablet\n").GetAwaiter().GetResult();
    }

    private async Task<(int ReviewId, PairSummary Pair)> RunReviewAsync()
    {
        var reviewId = await _harness.RunReviewAsync(_harness.City);
        var review = await _harness.Reviews(_harness.City).GetAsync(reviewId, null, _ct);
        return (reviewId, Assert.Single(review!.Pairs.Items));
    }

    [Fact]
    public async Task Running_a_review_flags_confusable_pairs_for_human_review()
    {
        var (reviewId, pair) = await RunReviewAsync();

        Assert.Equal(("Taxim 1g", "Taxim-O 200"), (pair.FirstBrandName, pair.SecondBrandName));
        Assert.Equal(PairStatus.Pending, pair.Status);

        var summary = Assert.Single(await _harness.Reviews(_harness.City).ListAsync(_ct));
        Assert.Equal((reviewId, 4, 1, 1), (summary.Id, summary.MedicineCount, summary.PairCount, summary.PendingCount));

        var details = await _harness.Reviews(_harness.City).GetPairAsync(pair.Id, _ct);
        Assert.Equal("Cefotaxime 1 g", details!.First.Composition);
        Assert.Contains(details.Reasons, r => r.Contains("Different dosage forms (Injection vs Tablet)"));
    }

    [Fact]
    public async Task A_decision_updates_the_pair_and_is_audited()
    {
        var (reviewId, pair) = await RunReviewAsync();

        var recorded = await _harness.Reviews(_harness.City).RecordDecisionAsync(
            pair.Id, new DecisionInput(PairStatus.Confirmed, "Both stocked in ward 3", "Tall Man lettering: TAXIM / TAXIM-O"), _ct);

        Assert.True(recorded);
        var details = await _harness.Reviews(_harness.City).GetPairAsync(pair.Id, _ct);
        Assert.Equal(PairStatus.Confirmed, details!.Status);
        var decision = Assert.Single(details.Decisions);
        Assert.Equal(("Chitra (City)", "Tall Man lettering: TAXIM / TAXIM-O"), (decision.Reviewer, decision.Mitigation));

        var confirmedOnly = await _harness.Reviews(_harness.City).GetAsync(reviewId, PairStatus.Confirmed, _ct);
        var pendingOnly = await _harness.Reviews(_harness.City).GetAsync(reviewId, PairStatus.Pending, _ct);
        Assert.Single(confirmedOnly!.Pairs.Items);
        Assert.Empty(pendingOnly!.Pairs.Items);

        await using var context = _harness.Context(_harness.Admin);
        Assert.Single(await context.AuditEntries.Where(a => a.Action == "Pair.Decided" && a.EntityId == pair.Id.ToString()).ToListAsync(_ct));
    }

    [Fact]
    public async Task Dismissing_without_a_reason_is_refused()
    {
        var (_, pair) = await RunReviewAsync();

        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _harness.Reviews(_harness.City).RecordDecisionAsync(pair.Id, new DecisionInput(PairStatus.Dismissed, " ", null), _ct));
    }

    [Fact]
    public async Task Another_hospital_cannot_see_or_decide_on_the_pairs()
    {
        var (reviewId, pair) = await RunReviewAsync();

        Assert.Null(await _harness.Reviews(_harness.District).GetAsync(reviewId, null, _ct));
        Assert.Null(await _harness.Reviews(_harness.District).GetPairAsync(pair.Id, _ct));
        Assert.False(await _harness.Reviews(_harness.District).RecordDecisionAsync(
            pair.Id, new DecisionInput(PairStatus.Confirmed, null, null), _ct));
        Assert.Empty(await _harness.Reviews(_harness.District).ListAsync(_ct));
    }

    [Fact]
    public async Task A_review_needs_at_least_two_medicines()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _harness.Reviews(_harness.District).RequestAsync(_ct));
    }

    [Fact]
    public async Task Pharmaceutical_companies_cannot_run_catalogue_reviews()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _harness.Reviews(_harness.Acme).RequestAsync(_ct));
    }

    public void Dispose() => _harness.Dispose();
}
