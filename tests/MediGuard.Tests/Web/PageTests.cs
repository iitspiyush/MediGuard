using System.Net;
using MediGuard.Tests.Support;

namespace MediGuard.Tests.Web;

/// <summary>Renders every page as the roles that use it, through real sign-in and the real database.</summary>
public class PageTests(MediGuardWebFactory factory) : IClassFixture<MediGuardWebFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Anonymous_visitors_are_sent_to_the_login_page()
    {
        var response = await factory.CreateBrowser().GetAsync("/Catalogue", _ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", response.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task A_wrong_password_is_rejected()
    {
        var client = factory.CreateBrowser();
        var token = await MediGuardWebFactory.GetAntiforgeryTokenAsync(client, "/Account/Login");

        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = MediGuardWebFactory.AcmeScreener,
            ["Password"] = "not-the-password",
            ["__RequestVerificationToken"] = token
        }), _ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Invalid email or password", await response.Content.ReadAsStringAsync(_ct));
    }

    [Theory]
    [InlineData(MediGuardWebFactory.AcmeScreener, "/", "Brand name screening")]
    [InlineData(MediGuardWebFactory.AcmeScreener, "/Catalogue?search=Losa", "Losacar 50")]
    [InlineData(MediGuardWebFactory.AcmeScreener, "/Screenings", "Brand name screenings")]
    [InlineData(MediGuardWebFactory.AcmeScreener, "/Screenings/Create", "Screen a proposed brand name")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "/", "Catalogue review")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "/Catalogue?scope=Organisation", "Our catalogue")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "/Catalogue", "25 medicine(s)")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "/Catalogue?scope=Reference", "91 medicine(s)")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "/Catalogue/Import", "Import a catalogue CSV")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "/Catalogue/Imports", "city-hospital-catalogue.csv")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "/Reviews", "Run a new review")]
    [InlineData(MediGuardWebFactory.CityReviewer, "/Reviews", "Catalogue reviews")]
    [InlineData(MediGuardWebFactory.AdminEmail, "/Admin/Organisations", "City General Hospital")]
    [InlineData(MediGuardWebFactory.AdminEmail, "/Admin/Users", "reviewer@cityhospital.test")]
    [InlineData(MediGuardWebFactory.AdminEmail, "/Admin/CreateUser", "Initial password")]
    [InlineData(MediGuardWebFactory.AdminEmail, "/Admin/Audit?filter=Catalogue", "Catalogue.Imported")]
    [InlineData(MediGuardWebFactory.AdminEmail, "/Catalogue/Create", "shared reference catalogue")]
    public async Task Pages_render_for_their_roles(string email, string path, string expectedText)
    {
        var client = await factory.SignInAsync(email);

        var response = await client.GetAsync(path, _ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(expectedText, await response.Content.ReadAsStringAsync(_ct));
    }

    [Theory]
    [InlineData(MediGuardWebFactory.AcmeScreener, "/Reviews")]
    [InlineData(MediGuardWebFactory.AcmeScreener, "/Catalogue/Import")]
    [InlineData(MediGuardWebFactory.AcmeScreener, "/Admin/Users")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "/Screenings")]
    [InlineData(MediGuardWebFactory.CityReviewer, "/Catalogue/Import")]
    public async Task Roles_cannot_open_other_workflows(string email, string path)
    {
        var client = await factory.SignInAsync(email);

        var response = await client.GetAsync(path, _ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", response.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task Screening_through_the_form_shows_an_explained_report()
    {
        var client = await factory.SignInAsync(MediGuardWebFactory.AcmeScreener);
        var token = await MediGuardWebFactory.GetAntiforgeryTokenAsync(client, "/Screenings/Create");

        var post = await client.PostAsync("/Screenings/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["ProposedName"] = "Telmakind 40",
            ["Ingredients"] = "Olmesartan",
            ["DosageForm"] = "Tablet",
            ["__RequestVerificationToken"] = token
        }), _ct);

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var report = await client.GetStringAsync(post.Headers.Location, _ct);

        Assert.Contains("Similarity report: Telmakind 40", report);
        Assert.Contains("Telmikind 40", report);
        Assert.Contains("No active ingredients in common", report);
        Assert.Contains("not probabilities of medication error", report);
    }

    [Fact]
    public async Task Posting_without_an_antiforgery_token_is_refused()
    {
        var client = await factory.SignInAsync(MediGuardWebFactory.AcmeScreener);

        var response = await client.PostAsync("/Screenings/Create",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["ProposedName"] = "Telmakind" }), _ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Review_workflow_runs_and_records_a_decision_through_the_pages()
    {
        var pharmacist = await factory.SignInAsync(MediGuardWebFactory.CityPharmacist);
        var token = await MediGuardWebFactory.GetAntiforgeryTokenAsync(pharmacist, "/Reviews");

        var run = await pharmacist.PostAsync("/Reviews/Run",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }), _ct);
        Assert.Equal(HttpStatusCode.Redirect, run.StatusCode);

        var reviewPath = run.Headers.Location!.OriginalString;
        var reviewPage = await MediGuardWebFactory.WaitUntilAsync(pharmacist, reviewPath, html => html.Contains(">Completed<"));
        Assert.Contains("<strong>Taxim 1 g</strong> / <strong>Taxim-O 200</strong>", reviewPage);

        var pairLink = System.Text.RegularExpressions.Regex.Match(reviewPage, "href=\"(/Reviews/Pair/\\d+)\"").Groups[1].Value;
        var reviewer = await factory.SignInAsync(MediGuardWebFactory.CityReviewer);
        var decisionToken = await MediGuardWebFactory.GetAntiforgeryTokenAsync(reviewer, pairLink);

        var dismissWithoutReason = await reviewer.PostAsync(pairLink.Replace("/Pair/", "/Decide/"), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Decision.Outcome"] = "Dismissed",
            ["__RequestVerificationToken"] = decisionToken
        }), _ct);
        Assert.Contains("Explain why the pair is being dismissed", await dismissWithoutReason.Content.ReadAsStringAsync(_ct));

        var confirm = await reviewer.PostAsync(pairLink.Replace("/Pair/", "/Decide/"), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Decision.Outcome"] = "Confirmed",
            ["Decision.Mitigation"] = "Tall Man lettering",
            ["__RequestVerificationToken"] = decisionToken
        }), _ct);
        Assert.Equal(HttpStatusCode.Redirect, confirm.StatusCode);

        var pairPage = await reviewer.GetStringAsync(pairLink, _ct);
        Assert.Contains("Confirmed confusable", pairPage);
        Assert.Contains("Mitigation: Tall Man lettering", pairPage);
        Assert.Contains("Dr. Vikram Iyer", pairPage);
    }

    [Fact]
    public async Task Another_hospitals_pair_is_not_found()
    {
        var client = await factory.SignInAsync(MediGuardWebFactory.CityReviewer);

        var response = await client.GetAsync("/Reviews/Pair/999999", _ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
