using System.Net;
using System.Text.RegularExpressions;
using MediGuard.Tests.Support;

namespace MediGuard.Tests.Web;

/// <summary>
/// The application shell through the real pages: role-specific dashboards and navigation,
/// the signed-in identity, and the theme assets every page depends on.
/// </summary>
public partial class InterfaceTests(MediGuardWebFactory factory) : IClassFixture<MediGuardWebFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(MediGuardWebFactory.AdminEmail, "Platform administration", "Run a catalogue review")]
    [InlineData(MediGuardWebFactory.AcmeScreener, "Screen a new name", "Platform administration")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "Run a catalogue review", "Screen a new name")]
    [InlineData(MediGuardWebFactory.CityReviewer, "Pair review", "Run a catalogue review")]
    public async Task Each_role_gets_its_own_dashboard(string email, string expected, string absent)
    {
        var client = await factory.SignInAsync(email);

        var dashboard = await client.GetStringAsync("/", _ct);

        Assert.Contains(expected, dashboard);
        Assert.DoesNotContain(absent, dashboard);
    }

    [Fact]
    public async Task Dashboard_figures_come_from_the_organisations_own_data()
    {
        var pharmacist = await factory.SignInAsync(MediGuardWebFactory.CityPharmacist);
        var screener = await factory.SignInAsync(MediGuardWebFactory.AcmeScreener);

        var hospital = await pharmacist.GetStringAsync("/", _ct);
        var company = await screener.GetStringAsync("/", _ct);

        // The demo hospital catalogue has 25 entries and the reference catalogue 91 (see PageTests).
        Assert.Matches(@"Catalogue entries</span>[\s\S]*?<div class=""stat-value"">25</div>", hospital);
        Assert.Contains("91 market medicines", hospital);
        Assert.Contains("against 91 medicines in the reference catalogue", company);
    }

    [Theory]
    [InlineData(MediGuardWebFactory.AdminEmail, new[] { "/Admin/Organisations", "/Admin/Users", "/Admin/Audit", "/Catalogue/Import" }, new[] { "/Screenings", "/Reviews" })]
    [InlineData(MediGuardWebFactory.AcmeScreener, new[] { "/Screenings/Create", "/Screenings" }, new[] { "/Admin/", "/Reviews", "/Catalogue/Import" })]
    [InlineData(MediGuardWebFactory.CityPharmacist, new[] { "/Reviews", "/Catalogue/Import", "/Catalogue/Imports" }, new[] { "/Admin/", "/Screenings" })]
    [InlineData(MediGuardWebFactory.CityReviewer, new[] { "/Reviews" }, new[] { "/Admin/", "/Screenings", "/Catalogue/Import" })]
    public async Task Navigation_shows_only_what_the_role_can_open(string email, string[] shown, string[] hidden)
    {
        var client = await factory.SignInAsync(email);

        var links = NavigationLinks(await client.GetStringAsync("/", _ct));

        foreach (var path in shown)
            Assert.Contains(links, link => link == path);
        foreach (var path in hidden)
            Assert.DoesNotContain(links, link => link.StartsWith(path, StringComparison.Ordinal));

        // Every navigation link must open for this user, with no redirect to sign-in or access denied.
        foreach (var link in links)
        {
            var response = await client.GetAsync(link, _ct);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{email}: {link} returned {(int)response.StatusCode}");
        }
    }

    [Theory]
    [InlineData(MediGuardWebFactory.AcmeScreener, "/Screenings", "/Screenings")]
    [InlineData(MediGuardWebFactory.AcmeScreener, "/Screenings/Create", "/Screenings/Create")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "/Catalogue", "/Catalogue?scope=Organisation")]
    [InlineData(MediGuardWebFactory.CityPharmacist, "/Catalogue?scope=Reference", "/Catalogue?scope=Reference")]
    [InlineData(MediGuardWebFactory.AdminEmail, "/Admin/CreateUser", "/Admin/Users")]
    [InlineData(MediGuardWebFactory.AdminEmail, "/", "/")]
    public async Task The_current_page_is_highlighted_in_the_navigation(string email, string path, string activeLink)
    {
        var client = await factory.SignInAsync(email);

        var page = await client.GetStringAsync(path, _ct);

        var active = ActiveLinks().Matches(page).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
        Assert.Equal([activeLink], active);
    }

    [Fact]
    public async Task The_profile_shows_the_signed_in_identity()
    {
        var admin = await factory.SignInAsync(MediGuardWebFactory.AdminEmail);
        var reviewer = await factory.SignInAsync(MediGuardWebFactory.CityReviewer);

        var adminPage = await admin.GetStringAsync("/Catalogue", _ct);
        var reviewerPage = await reviewer.GetStringAsync("/Reviews", _ct);

        Assert.Contains($"data-profile-email>{MediGuardWebFactory.AdminEmail}<", adminPage);
        Assert.Contains("Platform Administrator", adminPage);
        Assert.Contains("MediGuard platform", adminPage);

        Assert.Contains($"data-profile-email>{MediGuardWebFactory.CityReviewer}<", reviewerPage);
        Assert.Contains("Dr. Vikram Iyer", reviewerPage);
        Assert.Contains("City General Hospital", reviewerPage);
        Assert.DoesNotContain("Platform Administrator", reviewerPage);
    }

    [Fact]
    public async Task The_saved_theme_is_applied_before_the_stylesheet_loads()
    {
        var client = factory.CreateBrowser();

        var login = await client.GetStringAsync("/Account/Login", _ct);
        var script = await client.GetAsync("/js/theme-init.js", _ct);

        var themeScript = login.IndexOf("/js/theme-init.js", StringComparison.Ordinal);
        var stylesheet = login.IndexOf("/css/site.css", StringComparison.Ordinal);
        Assert.InRange(themeScript, 0, stylesheet);
        Assert.Contains("<html lang=\"en\" data-bs-theme=\"light\">", login);
        Assert.Equal(HttpStatusCode.OK, script.StatusCode);
        Assert.Contains("mediguard-theme", await script.Content.ReadAsStringAsync(_ct));
    }

    [Fact]
    public async Task The_sign_in_page_offers_no_public_registration()
    {
        var page = await factory.CreateBrowser().GetStringAsync("/Account/Login", _ct);

        Assert.Contains("data-password-toggle=\"Password\"", page);
        Assert.DoesNotContain("/Account/Register", page, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/Account/ForgotPassword", page, StringComparison.OrdinalIgnoreCase);
    }

    private static List<string> NavigationLinks(string html)
    {
        var sidebar = html[html.IndexOf("<nav class=\"sidebar-inner\">", StringComparison.Ordinal)..];
        sidebar = sidebar[..sidebar.IndexOf("</nav>", StringComparison.Ordinal)];
        return SidebarLinks().Matches(sidebar).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).Distinct().ToList();
    }

    [GeneratedRegex("class=\"sidebar-link[^\"]*\"[^>]*href=\"([^\"]+)\"")]
    private static partial Regex SidebarLinks();

    [GeneratedRegex("class=\"sidebar-link active\" aria-current=\"page\" href=\"([^\"]+)\"")]
    private static partial Regex ActiveLinks();
}
