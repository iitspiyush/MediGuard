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

    [Theory]
    [InlineData(MediGuardWebFactory.AdminEmail, new[] { "/Admin/CreateUser" }, new[] { "/Reviews/Run", "/Screenings/Create" })]
    [InlineData(MediGuardWebFactory.AcmeScreener, new[] { "/Screenings/Create" }, new[] { "/Reviews/Run", "/Admin/" })]
    [InlineData(MediGuardWebFactory.CityPharmacist, new[] { "/Reviews/Run", "/Catalogue/Import" }, new[] { "/Screenings/Create", "/Admin/" })]
    [InlineData(MediGuardWebFactory.CityReviewer, new[] { "/Reviews" }, new[] { "/Reviews/Run", "/Catalogue/Import", "/Screenings/Create" })]
    public async Task Quick_actions_offer_only_what_the_role_can_do(string email, string[] shown, string[] hidden)
    {
        var client = await factory.SignInAsync(email);

        var page = await client.GetStringAsync("/Home/About", _ct);
        var menu = Between(page, "class=\"dropdown-menu dropdown-menu-end quick-menu\"", "</div>");

        foreach (var path in shown)
            Assert.Contains($"\"{path}", menu);
        foreach (var path in hidden)
            Assert.DoesNotContain($"\"{path}", menu);
    }

    [Fact]
    public async Task The_top_bar_searches_the_catalogue()
    {
        var client = await factory.SignInAsync(MediGuardWebFactory.CityReviewer);

        var page = await client.GetStringAsync("/Reviews", _ct);

        Assert.Matches(@"<form class=""topbar-search[^""]*"" method=""get"" role=""search"" action=""/Catalogue""", page);
        Assert.Contains("name=\"search\"", page);
    }

    [Fact]
    public async Task Notifications_list_the_organisations_own_waiting_work()
    {
        var zenith = await factory.SignInAsync(MediGuardWebFactory.ZenithScreener);
        var acme = await factory.SignInAsync(MediGuardWebFactory.AcmeScreener);
        var token = await MediGuardWebFactory.GetAntiforgeryTokenAsync(zenith, "/Screenings/Create");

        var post = await zenith.PostAsync("/Screenings/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["ProposedName"] = "Dolo 600",
            ["Ingredients"] = "Paracetamol",
            ["DosageForm"] = "Tablet",
            ["__RequestVerificationToken"] = token
        }), _ct);
        var reportPath = post.Headers.Location!.OriginalString;

        var zenithMenu = Between(await zenith.GetStringAsync("/Home/About", _ct), "class=\"dropdown-menu dropdown-menu-end notification-menu\"", "</div>\n</div>");
        var acmeMenu = Between(await acme.GetStringAsync("/Home/About", _ct), "class=\"dropdown-menu dropdown-menu-end notification-menu\"", "</div>\n</div>");

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Contains($"href=\"{reportPath}\"", zenithMenu);
        Assert.Contains("Dolo 600", zenithMenu);
        Assert.DoesNotContain(reportPath, acmeMenu);
        Assert.DoesNotContain("Dolo 600", acmeMenu);
    }

    [Fact]
    public async Task Checking_a_medicine_from_the_dashboard_opens_its_results_workspace()
    {
        var client = await factory.SignInAsync(MediGuardWebFactory.ZenithScreener);
        var dashboard = await client.GetStringAsync("/", _ct);
        var token = await MediGuardWebFactory.GetAntiforgeryTokenAsync(client, "/");

        var post = await client.PostAsync("/Screenings/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["ProposedName"] = "Dolo 625",
            ["Ingredients"] = "Paracetamol",
            ["Strength"] = "625 mg",
            ["DosageForm"] = "Tablet",
            ["__RequestVerificationToken"] = token
        }), _ct);
        var reportPath = post.Headers.Location!.OriginalString;
        var report = WebUtility.HtmlDecode(await client.GetStringAsync(reportPath, _ct));

        // The dashboard form posts the screening fields to the existing screening action.
        Assert.Matches(@"<form method=""post"" class=""row[^""]*"" action=""/Screenings/Create""", dashboard);
        foreach (var field in new[] { "ProposedName", "Ingredients", "Strength", "DosageForm" })
            Assert.Contains($"name=\"{field}\"", dashboard);

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.StartsWith("/Screenings/Details/", reportPath);
        Assert.Contains($"Screening #{reportPath.Split('/').Last()}", report);
        Assert.Contains("Similarity report: Dolo 625", report);

        // Every match is in the summary table and has its own detail card and assessment form.
        var forms = Regex.Matches(report, "action=\"/Screenings/Decide/(\\d+)\"").Count;
        Assert.True(forms > 0);
        Assert.Equal(forms, Regex.Matches(report, "class=\"card match-card ").Count);
        Assert.Equal(forms, Regex.Matches(report, ">View details</a>").Count);
        Assert.Matches($@"Potential matches</span>[\s\S]*?<div class=""stat-value"">{forms}</div>", report);

        // The comparison comes from the detection engine's own context comparison.
        Assert.Contains("score-meter-label\">Look-alike<", report);
        Assert.Contains("score-meter-label\">Sound-alike<", report);
        Assert.Contains("score-meter-label\">Technical score<", report);
        Assert.Contains("Dolo 650", report);
        Assert.Contains("Different strengths", report);
        Assert.Contains("1 in common: PARACETAMOL", report);
        Assert.DoesNotContain(">Safe<", report, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(">Dangerous<", report, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_screening_with_no_matches_says_so_without_calling_the_name_safe()
    {
        var client = await factory.SignInAsync(MediGuardWebFactory.ZenithScreener);
        var token = await MediGuardWebFactory.GetAntiforgeryTokenAsync(client, "/Screenings/Create");

        var post = await client.PostAsync("/Screenings/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["ProposedName"] = "Qwyxzuvk",
            ["__RequestVerificationToken"] = token
        }), _ct);
        var report = await client.GetStringAsync(post.Headers.Location, _ct);

        Assert.Contains("No potential matches returned", report);
        Assert.Contains("This is not a finding that the name cannot be confused", report);
        Assert.DoesNotContain("action=\"/Screenings/Decide/", report);
        Assert.DoesNotContain(" safe", report, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Administrators_cannot_open_an_organisations_screening_results()
    {
        var screener = await factory.SignInAsync(MediGuardWebFactory.ZenithScreener);
        var admin = await factory.SignInAsync(MediGuardWebFactory.AdminEmail);
        var token = await MediGuardWebFactory.GetAntiforgeryTokenAsync(screener, "/Screenings/Create");
        var post = await screener.PostAsync("/Screenings/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["ProposedName"] = "Dolo 700",
            ["__RequestVerificationToken"] = token
        }), _ct);

        var response = await admin.GetAsync(post.Headers.Location, _ct);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("Dolo 700", await response.Content.ReadAsStringAsync(_ct));
    }

    private static string Between(string html, string start, string end)
    {
        var from = html.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, $"Missing {start}");
        var to = html.IndexOf(end, from + start.Length, StringComparison.Ordinal);
        return html[from..(to < 0 ? html.Length : to)];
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
