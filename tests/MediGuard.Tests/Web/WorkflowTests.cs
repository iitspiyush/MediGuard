using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using MediGuard.Tests.Support;

namespace MediGuard.Tests.Web;

/// <summary>Both business workflows end to end through the real pages and API.</summary>
public partial class WorkflowTests(MediGuardWebFactory factory) : IClassFixture<MediGuardWebFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string formPage, string action, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = await MediGuardWebFactory.GetAntiforgeryTokenAsync(client, formPage);
        return await client.PostAsync(action, new FormUrlEncodedContent(fields));
    }

    [Fact]
    public async Task Brand_screening_from_submission_to_a_reviewed_report()
    {
        var browser = await factory.SignInAsync(MediGuardWebFactory.AcmeScreener);

        var created = await PostFormAsync(browser, "/Screenings/Create", "/Screenings/Create", new()
        {
            ["ProposedName"] = "Telmax 40",
            ["Ingredients"] = "Telmisartan",
            ["DosageForm"] = "Tablet",
            ["Strength"] = "40 mg"
        });
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var reportPath = created.Headers.Location!.OriginalString;

        var report = await browser.GetStringAsync(reportPath, _ct);
        Assert.Contains("Awaiting review", report);
        var matchIds = MatchForm().Matches(report).Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(matchIds);

        // A dismissal without a reason is refused and the form explains why.
        var screeningId = reportPath.Split('/').Last();
        var refused = await PostFormAsync(browser, reportPath, $"/Screenings/Decide/{matchIds[0]}", new()
        {
            ["screeningId"] = screeningId,
            ["Outcome"] = "NotAConcern",
            ["Version"] = VersionOf(report, matchIds[0])
        });
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("Explain why the match is not a concern", await refused.Content.ReadAsStringAsync(_ct));

        foreach (var matchId in matchIds)
        {
            var page = await browser.GetStringAsync(reportPath, _ct);
            var saved = await PostFormAsync(browser, reportPath, $"/Screenings/Decide/{matchId}", new()
            {
                ["screeningId"] = screeningId,
                ["Outcome"] = "Concern",
                ["Version"] = VersionOf(page, matchId)
            });
            Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        }

        Assert.Contains("Reviewed", await browser.GetStringAsync(reportPath, _ct));
        Assert.Contains("Reviewed", await browser.GetStringAsync("/Screenings", _ct));

        // Another company cannot open the report.
        var zenith = await factory.SignInAsync(MediGuardWebFactory.ZenithScreener);
        Assert.Equal(HttpStatusCode.NotFound, (await zenith.GetAsync(reportPath, _ct)).StatusCode);
    }

    [Fact]
    public async Task Screening_assessments_through_the_api_detect_stale_versions()
    {
        var api = await ApiClientAsync(MediGuardWebFactory.AcmeScreener);
        var created = await api.PostAsJsonAsync("/api/screenings", new { proposedName = "Losarin", ingredients = new[] { "Valsartan" } }, _ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var match = (await created.Content.ReadFromJsonAsync<JsonElement>(_ct)).GetProperty("matches")[0];
        var matchId = match.GetProperty("id").GetInt32();
        var version = match.GetProperty("version").GetGuid();

        var decided = await api.PostAsJsonAsync($"/api/screenings/matches/{matchId}/decisions",
            new { outcome = "Concern", expectedVersion = version }, _ct);
        Assert.Equal(HttpStatusCode.OK, decided.StatusCode);
        Assert.Equal("Concern", (await decided.Content.ReadFromJsonAsync<JsonElement>(_ct)).GetProperty("matches")[0].GetProperty("assessment").GetString());

        var stale = await api.PostAsJsonAsync($"/api/screenings/matches/{matchId}/decisions",
            new { outcome = "NotAConcern", comment = "late", expectedVersion = version }, _ct);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        var missingReason = await api.PostAsJsonAsync($"/api/screenings/matches/{matchId}/decisions", new { outcome = "NotAConcern" }, _ct);
        Assert.Equal(HttpStatusCode.BadRequest, missingReason.StatusCode);

        var otherCompany = await ApiClientAsync(MediGuardWebFactory.ZenithScreener);
        var hidden = await otherCompany.PostAsJsonAsync($"/api/screenings/matches/{matchId}/decisions", new { outcome = "Concern" }, _ct);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    private async Task<HttpClient> ApiClientAsync(string email)
    {
        var client = factory.CreateBrowser();
        var response = await client.PostAsJsonAsync("/api/auth/token", new { email, password = MediGuardWebFactory.Password }, _ct);
        response.EnsureSuccessStatusCode();
        var token = (await response.Content.ReadFromJsonAsync<JsonElement>(_ct)).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static string VersionOf(string html, string matchId) =>
        Regex.Match(html, $"action=\"/Screenings/Decide/{matchId}\"[\\s\\S]*?name=\"Version\" value=\"([^\"]+)\"").Groups[1].Value;

    [GeneratedRegex("action=\"/Screenings/Decide/(\\d+)\"")]
    private static partial Regex MatchForm();
}
