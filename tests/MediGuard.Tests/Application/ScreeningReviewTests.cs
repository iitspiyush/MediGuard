using MediGuard.Application;
using MediGuard.Application.Screening;
using MediGuard.Domain;
using MediGuard.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Tests.Application;

/// <summary>The review step of brand screening: assessing each listed match and tracking the screening's status.</summary>
public class ScreeningReviewTests : IDisposable
{
    private readonly ServiceHarness _harness = new();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public ScreeningReviewTests()
    {
        _harness.ImportAsync(_harness.Admin,
            "BrandName,Ingredients,DosageForm\n" +
            "Losar 50,Losartan 50 mg,Tablet\n" +
            "Losacar 50,Losartan 50 mg,Tablet\n" +
            "Amlong 5,Amlodipine 5 mg,Tablet\n").GetAwaiter().GetResult();
    }

    private async Task<ScreeningReport> ScreenAsync()
    {
        var id = await _harness.Screening(_harness.Acme).ScreenAsync(new ScreeningInput("Losarin", ["Valsartan"], "Tablet", null, null), _ct);
        return (await _harness.Screening(_harness.Acme).GetReportAsync(id, _ct))!;
    }

    [Fact]
    public async Task A_new_screening_awaits_review_and_records_its_cut_off()
    {
        var report = await ScreenAsync();

        Assert.Equal(ScreeningStatus.AwaitingReview, report.Status);
        Assert.Equal(new MediGuard.Detection.DetectionOptions().ScreeningMinimumScore, report.MinimumScore);
        Assert.All(report.Matches, m => Assert.Equal(MatchAssessment.Pending, m.Assessment));
    }

    [Fact]
    public async Task Assessing_every_match_moves_the_screening_through_its_statuses()
    {
        var report = await ScreenAsync();
        var (first, second) = (report.Matches[0], report.Matches[1]);

        await _harness.Screening(_harness.Acme).RecordDecisionAsync(first.Id, new ScreeningDecisionInput(MatchAssessment.Concern, null, first.Version), _ct);
        await _harness.Screening(_harness.Acme).RecordDecisionAsync(second.Id, new ScreeningDecisionInput(MatchAssessment.NeedsDiscussion, "Ask regulatory", second.Version), _ct);
        Assert.Equal(ScreeningStatus.NeedsDiscussion, (await _harness.Screening(_harness.Acme).GetReportAsync(report.Id, _ct))!.Status);

        var current = (await _harness.Screening(_harness.Acme).GetReportAsync(report.Id, _ct))!.Matches[1];
        await _harness.Screening(_harness.Acme).RecordDecisionAsync(second.Id, new ScreeningDecisionInput(MatchAssessment.NotAConcern, "Different market segment", current.Version), _ct);

        var reviewed = (await _harness.Screening(_harness.Acme).GetReportAsync(report.Id, _ct))!;
        Assert.Equal(ScreeningStatus.Reviewed, reviewed.Status);
        Assert.Equal(2, reviewed.Matches[1].Decisions.Count);
        Assert.Equal("Asha (Acme)", reviewed.Matches[1].Decisions[0].DecidedBy);

        var summary = Assert.Single(await _harness.Screening(_harness.Acme).ListAsync(_ct));
        Assert.Equal((ScreeningStatus.Reviewed, 0, 1), (summary.Status, summary.PendingCount, summary.ConcernCount));

        await using var context = _harness.Context(_harness.Admin);
        Assert.Equal(3, await context.AuditEntries.CountAsync(a => a.Action == "Screening.MatchDecided", _ct));
    }

    [Fact]
    public async Task Not_a_concern_requires_a_reason()
    {
        var match = (await ScreenAsync()).Matches[0];

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => _harness.Screening(_harness.Acme)
            .RecordDecisionAsync(match.Id, new ScreeningDecisionInput(MatchAssessment.NotAConcern, "  "), _ct));
        Assert.Contains("why the match is not a concern", error.Message);
    }

    [Fact]
    public async Task An_assessment_made_from_an_outdated_report_is_refused()
    {
        var match = (await ScreenAsync()).Matches[0];
        await _harness.Screening(_harness.Acme).RecordDecisionAsync(match.Id, new ScreeningDecisionInput(MatchAssessment.Concern, null, match.Version), _ct);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => _harness.Screening(_harness.Acme)
            .RecordDecisionAsync(match.Id, new ScreeningDecisionInput(MatchAssessment.NotAConcern, "Stale view", match.Version), _ct));
    }

    [Fact]
    public async Task Another_company_cannot_see_or_assess_the_matches()
    {
        var report = await ScreenAsync();

        Assert.Null(await _harness.Screening(_harness.Zenith).RecordDecisionAsync(
            report.Matches[0].Id, new ScreeningDecisionInput(MatchAssessment.NotAConcern, "Not ours"), _ct));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _harness.Screening(_harness.City).RecordDecisionAsync(
            report.Matches[0].Id, new ScreeningDecisionInput(MatchAssessment.Concern, null), _ct));

        Assert.Equal(MatchAssessment.Pending, (await _harness.Screening(_harness.Acme).GetReportAsync(report.Id, _ct))!.Matches[0].Assessment);
    }

    public void Dispose() => _harness.Dispose();
}
