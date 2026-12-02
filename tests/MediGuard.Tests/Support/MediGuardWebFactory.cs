using System.Net;
using System.Text.RegularExpressions;
using MediGuard.Infrastructure.Persistence;
using MediGuard.Web.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediGuard.Tests.Support;

/// <summary>
/// Runs the real web application against an in-memory SQLite database seeded by the
/// application's own development seeder, with a password generated for this test run.
/// </summary>
public sealed partial class MediGuardWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@mediguard.test";
    public const string AcmeScreener = "screener@acme-pharma.test";
    public const string ZenithScreener = "screener@zenith-pharma.test";
    public const string CityPharmacist = "pharmacist@cityhospital.test";
    public const string CityReviewer = "reviewer@cityhospital.test";

    // Generated per run so no credential lives in source control.
    public static readonly string Password = $"Mg!{Guid.NewGuid():N}aZ9";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    private Dictionary<string, string?> Settings => new()
    {
        ["ConnectionStrings:MediGuard"] = "unused-sqlite-is-substituted",
        ["Seed:AdminEmail"] = AdminEmail,
        ["Seed:AdminPassword"] = Password,
        ["Seed:DemoPassword"] = Password,
        ["Seed:DemoData"] = "true"
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // UseSetting (not ConfigureAppConfiguration) so Program.cs sees the values while it builds services.
        foreach (var (key, value) in Settings)
            builder.UseSetting(key, value);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<MediGuardDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<MediGuardDbContext>>();
            services.AddDbContext<MediGuardDbContext>(options => options.UseSqlite(_connection));
        });
    }

    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(Settings).Build();
        await DatabaseSeeder.SeedAsync(Services, configuration, NullLogger.Instance);
    }

    public HttpClient CreateBrowser() =>
        CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

    /// <summary>Signs in through the real login form and returns a client carrying the auth cookie.</summary>
    public async Task<HttpClient> SignInAsync(string email)
    {
        var client = CreateBrowser();
        var token = await GetAntiforgeryTokenAsync(client, "/Account/Login");

        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = Password,
            ["__RequestVerificationToken"] = token
        }));

        if (response.StatusCode != HttpStatusCode.Redirect)
            throw new InvalidOperationException($"Sign-in for {email} failed with {response.StatusCode}.");

        return client;
    }

    /// <summary>Reviews run in the background worker; polls a page or API resource until the run has finished.</summary>
    public static async Task<string> WaitUntilAsync(HttpClient client, string path, Func<string, bool> finished)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var body = await client.GetStringAsync(path);
            if (finished(body))
                return body;
            await Task.Delay(100);
        }

        throw new TimeoutException($"{path} did not finish within 10 seconds.");
    }

    public static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path);
        var match = AntiforgeryField().Match(html);
        return match.Success ? match.Groups[1].Value : throw new InvalidOperationException($"No antiforgery token on {path}.");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();
}
