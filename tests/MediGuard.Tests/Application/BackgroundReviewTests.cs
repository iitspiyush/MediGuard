using MediGuard.Application;
using MediGuard.Application.Reviews;
using MediGuard.Domain;
using MediGuard.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Tests.Application;

/// <summary>The queued review lifecycle: claiming, completing, failing and recovering abandoned runs.</summary>
public class BackgroundReviewTests : IDisposable
{
    private readonly ServiceHarness _harness = new();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public BackgroundReviewTests()
    {
        _harness.ImportAsync(_harness.City,
            "BrandName,Ingredients,DosageForm\nTaxim 1g,Cefotaxime 1 g,Injection\nTaxim-O 200,Cefixime 200 mg,Tablet\n").GetAwaiter().GetResult();
        _harness.ImportAsync(_harness.District,
            "BrandName,Ingredients,DosageForm\nDolo 650,Paracetamol 650 mg,Tablet\nDolo 500,Paracetamol 500 mg,Tablet\n").GetAwaiter().GetResult();
    }

    private async Task<ReviewSummary> SummaryAsync(TestUser user, int id) =>
        (await _harness.Reviews(user).GetAsync(id, null, _ct))!.Summary;

    [Fact]
    public async Task A_requested_review_is_queued_then_completed_by_the_processor()
    {
        var id = await _harness.Reviews(_harness.City).RequestAsync(_ct);
        Assert.Equal(ReviewRunStatus.Queued, (await SummaryAsync(_harness.City, id)).Status);

        Assert.Equal(id, await _harness.Processor().ClaimNextAsync(_ct));
        Assert.Equal(ReviewRunStatus.Running, (await SummaryAsync(_harness.City, id)).Status);

        await _harness.Processor().RunAsync(id, _ct);

        var summary = await SummaryAsync(_harness.City, id);
        Assert.Equal((ReviewRunStatus.Completed, 2, 1), (summary.Status, summary.MedicineCount, summary.PairCount));
        Assert.NotNull(summary.CompletedAt);

        await using var context = _harness.Context(_harness.Admin);
        var completed = await context.AuditEntries.SingleAsync(a => a.Action == "Review.Completed", _ct);
        Assert.Equal(("city", _harness.City.OrganisationId), (completed.UserId, completed.OrganisationId));
    }

    [Fact]
    public async Task Each_review_only_analyses_its_own_hospital_catalogue()
    {
        var city = await _harness.RunReviewAsync(_harness.City);
        var district = await _harness.RunReviewAsync(_harness.District);

        var cityPair = Assert.Single((await _harness.Reviews(_harness.City).GetAsync(city, null, _ct))!.Pairs.Items);
        var districtPair = Assert.Single((await _harness.Reviews(_harness.District).GetAsync(district, null, _ct))!.Pairs.Items);
        Assert.StartsWith("Taxim", cityPair.FirstBrandName);
        Assert.StartsWith("Dolo", districtPair.FirstBrandName);
        Assert.Null(await _harness.Reviews(_harness.City).GetAsync(district, null, _ct));
    }

    [Fact]
    public async Task Only_one_review_per_hospital_can_be_queued_or_running()
    {
        await _harness.Reviews(_harness.City).RequestAsync(_ct);

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => _harness.Reviews(_harness.City).RequestAsync(_ct));
        Assert.Contains("already queued or running", error.Message);

        // Another hospital is unaffected.
        await _harness.Reviews(_harness.District).RequestAsync(_ct);
    }

    [Fact]
    public async Task Two_workers_cannot_claim_the_same_review()
    {
        var id = await _harness.Reviews(_harness.City).RequestAsync(_ct);

        await using var firstContext = _harness.Context(new TestUser(null));
        await using var secondContext = _harness.Context(new TestUser(null));
        var first = await firstContext.CatalogueReviews.IgnoreQueryFilters().SingleAsync(r => r.Id == id, _ct);
        var second = await secondContext.CatalogueReviews.IgnoreQueryFilters().SingleAsync(r => r.Id == id, _ct);

        first.Start();
        await firstContext.SaveChangesAsync(_ct);
        second.Start();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondContext.SaveChangesAsync(_ct));

        Assert.Null(await _harness.Processor().ClaimNextAsync(_ct));
    }

    [Fact]
    public async Task A_failed_run_records_a_generic_reason_and_frees_the_hospital_to_try_again()
    {
        var id = await _harness.Reviews(_harness.City).RequestAsync(_ct);
        await _harness.Processor().ClaimNextAsync(_ct);

        await _harness.Processor().FailAsync(id, CatalogueReviewProcessor.UnexpectedFailure, _ct);

        var summary = await SummaryAsync(_harness.City, id);
        Assert.Equal(ReviewRunStatus.Failed, summary.Status);
        Assert.Equal(CatalogueReviewProcessor.UnexpectedFailure, summary.FailureReason);
        await _harness.Reviews(_harness.City).RequestAsync(_ct);
    }

    [Fact]
    public async Task Abandoned_runs_are_requeued_and_eventually_failed()
    {
        var id = await _harness.Reviews(_harness.City).RequestAsync(_ct);

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            Assert.Equal(id, await _harness.Processor().ClaimNextAsync(_ct));
            // A zero lease treats every running review as abandoned, as after a crash.
            Assert.Equal(1, await _harness.Processor().RecoverAbandonedAsync(TimeSpan.Zero, maxAttempts: 3, _ct));
            var status = (await SummaryAsync(_harness.City, id)).Status;
            Assert.Equal(attempt < 3 ? ReviewRunStatus.Queued : ReviewRunStatus.Failed, status);
        }

        Assert.Contains("interrupted 3 times", (await SummaryAsync(_harness.City, id)).FailureReason);
    }

    [Fact]
    public async Task Review_pairs_are_paged_highest_score_first()
    {
        await _harness.ImportAsync(_harness.City,
            "BrandName,Ingredients,DosageForm\nTaxim 500,Cefotaxime 500 mg,Injection\nTaxim 250,Cefotaxime 250 mg,Injection\n");
        var id = await _harness.RunReviewAsync(_harness.City);

        var all = (await _harness.Reviews(_harness.City).GetAsync(id, null, _ct))!.Pairs;
        var firstPage = (await _harness.Reviews(_harness.City).GetAsync(id, null, 1, 2, _ct))!.Pairs;
        var secondPage = (await _harness.Reviews(_harness.City).GetAsync(id, null, 2, 2, _ct))!.Pairs;

        Assert.True(all.TotalCount > 2);
        Assert.Equal((2, all.TotalCount), (firstPage.Items.Count, firstPage.TotalCount));
        Assert.Equal(all.Items.Take(4).Select(p => p.Id), firstPage.Items.Concat(secondPage.Items).Select(p => p.Id));
        Assert.True(firstPage.Items[0].Score >= firstPage.Items[1].Score);
    }

    [Fact]
    public async Task A_running_review_within_its_lease_is_left_alone()
    {
        await _harness.Reviews(_harness.City).RequestAsync(_ct);
        await _harness.Processor().ClaimNextAsync(_ct);

        Assert.Equal(0, await _harness.Processor().RecoverAbandonedAsync(TimeSpan.FromMinutes(30), 3, _ct));
    }

    public void Dispose() => _harness.Dispose();
}
