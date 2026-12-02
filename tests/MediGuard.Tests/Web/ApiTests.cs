using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediGuard.Tests.Support;

namespace MediGuard.Tests.Web;

public class ApiTests(MediGuardWebFactory factory) : IClassFixture<MediGuardWebFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    private async Task<HttpClient> ApiClientAsync(string email)
    {
        var client = factory.CreateBrowser();
        var response = await client.PostAsJsonAsync("/api/auth/token", new { email, password = MediGuardWebFactory.Password }, _ct);
        response.EnsureSuccessStatusCode();

        var token = (await response.Content.ReadFromJsonAsync<JsonElement>(_ct)).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Requests_without_a_token_get_401_not_a_login_redirect()
    {
        var response = await factory.CreateBrowser().GetAsync("/api/medicines", _ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_credentials_get_401()
    {
        var response = await factory.CreateBrowser().PostAsJsonAsync(
            "/api/auth/token", new { email = MediGuardWebFactory.ZenithScreener, password = "wrong-password" }, _ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_browser_cookie_is_not_accepted_by_the_api()
    {
        var browser = await factory.SignInAsync(MediGuardWebFactory.AcmeScreener);

        var response = await browser.GetAsync("/api/screenings", _ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Medicines_can_be_searched()
    {
        var client = await ApiClientAsync(MediGuardWebFactory.AcmeScreener);

        var result = await client.GetFromJsonAsync<JsonElement>("/api/medicines?search=Taxim", _ct);

        Assert.Equal(2, result.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Screening_returns_a_report_that_other_companies_cannot_read()
    {
        var acme = await ApiClientAsync(MediGuardWebFactory.AcmeScreener);

        var created = await acme.PostAsJsonAsync("/api/screenings",
            new { proposedName = "Glycomat 500", ingredients = new[] { "Metformin" }, dosageForm = "Tablet" }, _ct);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var report = await created.Content.ReadFromJsonAsync<JsonElement>(_ct);
        var top = report.GetProperty("matches")[0];
        Assert.StartsWith("Glycomet", top.GetProperty("brandName").GetString());
        Assert.True(top.GetProperty("signals").GetProperty("score").GetDouble() >= 0.7);
        Assert.NotEmpty(top.GetProperty("reasons").EnumerateArray());

        var zenith = await ApiClientAsync(MediGuardWebFactory.ZenithScreener);
        var crossTenant = await zenith.GetAsync(created.Headers.Location, _ct);
        Assert.Equal(HttpStatusCode.NotFound, crossTenant.StatusCode);
    }

    [Fact]
    public async Task Invalid_screening_input_returns_problem_details()
    {
        var client = await ApiClientAsync(MediGuardWebFactory.AcmeScreener);

        var missingName = await client.PostAsJsonAsync("/api/screenings", new { ingredients = new[] { "Metformin" } }, _ct);
        var noLetters = await client.PostAsJsonAsync("/api/screenings", new { proposedName = "500 mg" }, _ct);

        Assert.Equal(HttpStatusCode.BadRequest, missingName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noLetters.StatusCode);
        Assert.Equal("application/problem+json", noLetters.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Hospital_users_cannot_screen_brand_names()
    {
        var client = await ApiClientAsync(MediGuardWebFactory.CityPharmacist);

        var response = await client.PostAsJsonAsync("/api/screenings", new { proposedName = "Glycomat" }, _ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Hospital_review_and_decision_work_end_to_end()
    {
        var pharmacist = await ApiClientAsync(MediGuardWebFactory.CityPharmacist);

        var run = await pharmacist.PostAsync("/api/reviews", null, _ct);
        Assert.Equal(HttpStatusCode.Accepted, run.StatusCode);
        var reviewPath = run.Headers.Location!.PathAndQuery;

        var completed = await MediGuardWebFactory.WaitUntilAsync(pharmacist, reviewPath, json =>
            JsonDocument.Parse(json).RootElement.GetProperty("summary").GetProperty("status").GetString() is "Completed" or "Failed");
        var review = JsonDocument.Parse(completed).RootElement;
        Assert.Equal("Completed", review.GetProperty("summary").GetProperty("status").GetString());
        var pairs = review.GetProperty("pairs").GetProperty("items");
        var pairId = pairs.EnumerateArray()
            .First(p => p.GetProperty("firstBrandName").GetString() == "Dolo 650" && p.GetProperty("secondBrandName").GetString() == "Dolo 500")
            .GetProperty("id").GetInt32();

        var reviewer = await ApiClientAsync(MediGuardWebFactory.CityReviewer);
        var decided = await reviewer.PostAsJsonAsync($"/api/pairs/{pairId}/decisions",
            new { outcome = "NeedsDiscussion", comment = "Both strengths stocked on ward 5" }, _ct);

        Assert.Equal(HttpStatusCode.OK, decided.StatusCode);
        var pair = await decided.Content.ReadFromJsonAsync<JsonElement>(_ct);
        Assert.Equal("NeedsDiscussion", pair.GetProperty("status").GetString());
        Assert.Equal("Dr. Vikram Iyer", pair.GetProperty("decisions")[0].GetProperty("reviewer").GetString());

        var reviewerCannotRun = await reviewer.PostAsync("/api/reviews", null, _ct);
        Assert.Equal(HttpStatusCode.Forbidden, reviewerCannotRun.StatusCode);

        var screener = await ApiClientAsync(MediGuardWebFactory.AcmeScreener);
        var crossTenant = await screener.GetAsync($"/api/pairs/{pairId}", _ct);
        Assert.Equal(HttpStatusCode.Forbidden, crossTenant.StatusCode);
    }
}
