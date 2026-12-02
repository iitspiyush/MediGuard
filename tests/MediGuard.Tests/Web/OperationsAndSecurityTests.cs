using System.Net;
using System.Net.Http.Json;
using MediGuard.Tests.Support;
using Microsoft.AspNetCore.Hosting;

namespace MediGuard.Tests.Web;

/// <summary>Security headers, rate limiting, health checks and behaviour when the database fails.</summary>
public class OperationsAndSecurityTests(MediGuardWebFactory factory) : IClassFixture<MediGuardWebFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pages_carry_a_content_security_policy_that_forbids_inline_script()
    {
        var response = await factory.CreateBrowser().GetAsync("/Account/Login", _ct);

        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("script-src 'self';", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
    }

    [Fact]
    public async Task No_page_contains_inline_script_that_the_policy_would_block()
    {
        var client = await factory.SignInAsync(MediGuardWebFactory.AcmeScreener);
        foreach (var path in new[] { "/", "/Screenings", "/Screenings/Create", "/Catalogue" })
        {
            var html = await client.GetStringAsync(path, _ct);
            Assert.DoesNotMatch("<script>(?!\\s*</script>)|onclick=|onchange=|onsubmit=", html);
        }
    }

    [Fact]
    public async Task Repeated_sign_in_attempts_from_one_address_are_throttled()
    {
        using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("Security:SignInAttemptsPerMinute", "3"));
        var client = limited.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/token", new { email = "nobody@example.test", password = "wrong-password" }, _ct);
            statuses.Add(response.StatusCode);
        }

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests], statuses);
    }

    [Fact]
    public async Task The_health_endpoint_is_anonymous_and_reports_a_working_database()
    {
        var response = await factory.CreateBrowser().GetAsync("/health", _ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(_ct));
    }

    [Fact]
    public async Task When_the_database_is_lost_health_fails_and_the_api_returns_problem_details()
    {
        await using var broken = new MediGuardWebFactory();
        await broken.InitializeAsync();
        var api = broken.CreateBrowser();
        var token = await api.PostAsJsonAsync("/api/auth/token",
            new { email = MediGuardWebFactory.AcmeScreener, password = MediGuardWebFactory.Password }, _ct);
        var accessToken = (await token.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(_ct)).GetProperty("accessToken").GetString();
        api.DefaultRequestHeaders.Authorization = new("Bearer", accessToken);

        broken.LoseDatabase();

        var health = await broken.CreateBrowser().GetAsync("/health", _ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);
        Assert.Equal("Unhealthy", await health.Content.ReadAsStringAsync(_ct));

        var failed = await api.GetAsync("/api/medicines", _ct);
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal("application/problem+json", failed.Content.Headers.ContentType?.MediaType);
        var body = await failed.Content.ReadAsStringAsync(_ct);
        Assert.DoesNotContain("SqliteException", body);
        Assert.DoesNotContain("<html", body);
    }
}
