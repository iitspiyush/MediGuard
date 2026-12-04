using MediGuard.Application;
using MediGuard.Application.Auditing;
using MediGuard.Application.Catalogue;
using MediGuard.Application.Catalogue.Nrces;
using MediGuard.Application.Reviews;
using MediGuard.Application.Screening;
using MediGuard.Detection;
using MediGuard.Domain;
using MediGuard.Infrastructure.Identity;
using MediGuard.Infrastructure.Persistence;

namespace MediGuard.Tests.Support;

/// <summary>
/// A database with two pharmaceutical companies, two hospitals and a user of each kind,
/// plus factories for application services acting as any of those users.
/// </summary>
public sealed class ServiceHarness : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly DetectionOptions _options = new();

    public ServiceHarness()
    {
        using var context = _database.CreateContext(new TestUser());
        var organisations = new[]
        {
            new Organisation("Acme Pharma", OrganisationType.PharmaceuticalCompany),
            new Organisation("Zenith Pharma", OrganisationType.PharmaceuticalCompany),
            new Organisation("City Hospital", OrganisationType.Hospital),
            new Organisation("District Hospital", OrganisationType.Hospital),
        };
        context.Organisations.AddRange(organisations);

        foreach (var (id, name) in new[] { ("admin", "Admin"), ("acme", "Asha (Acme)"), ("zenith", "Zubin (Zenith)"), ("city", "Chitra (City)"), ("district", "Dev (District)") })
            context.Users.Add(new ApplicationUser { Id = id, UserName = id, DisplayName = name });

        context.SaveChanges();

        Admin = new TestUser("admin", null, Roles.Administrator);
        Acme = new TestUser("acme", organisations[0].Id, Roles.BrandScreener);
        Zenith = new TestUser("zenith", organisations[1].Id, Roles.BrandScreener);
        City = new TestUser("city", organisations[2].Id, Roles.Pharmacist, Roles.Reviewer);
        District = new TestUser("district", organisations[3].Id, Roles.Pharmacist, Roles.Reviewer);
    }

    public TestUser Admin { get; }
    public TestUser Acme { get; }
    public TestUser Zenith { get; }
    public TestUser City { get; }
    public TestUser District { get; }

    public MediGuardDbContext Context(TestUser user) => _database.CreateContext(user);

    public CatalogueService Catalogue(TestUser user)
    {
        var context = Context(user);
        return new CatalogueService(context, user, Audit(context, user));
    }

    public NrcesImportService NrcesImport(TestUser user)
    {
        var context = Context(user);
        return new NrcesImportService(context, user, Audit(context, user));
    }

    public ScreeningService Screening(TestUser user)
    {
        var context = Context(user);
        return new ScreeningService(context, user, new LasaDetector(_options), _options, Audit(context, user), new UserDirectory(context));
    }

    public CatalogueReviewService Reviews(TestUser user)
    {
        var context = Context(user);
        return new CatalogueReviewService(context, user, _options, Audit(context, user), new UserDirectory(context), new NoOpQueue());
    }

    /// <summary>The background processor, as the worker would run it: no signed-in user.</summary>
    public CatalogueReviewProcessor Processor()
    {
        var anonymous = new TestUser(null);
        var context = Context(anonymous);
        return new CatalogueReviewProcessor(context, new LasaDetector(_options), Audit(context, anonymous));
    }

    /// <summary>Requests a review and processes it straight away, as the worker would.</summary>
    public async Task<int> RunReviewAsync(TestUser user)
    {
        var id = await Reviews(user).RequestAsync(TestContext.Current.CancellationToken);
        Assert.Equal(id, await Processor().ClaimNextAsync(TestContext.Current.CancellationToken));
        await Processor().RunAsync(id, TestContext.Current.CancellationToken);
        return id;
    }

    private sealed class NoOpQueue : IReviewQueue
    {
        public void Notify() { }
    }

    public async Task<ImportSummary> ImportAsync(TestUser user, string csv, string fileName = "catalogue.csv")
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(csv));
        return await Catalogue(user).ImportCsvAsync(stream, fileName, "Test data", TestContext.Current.CancellationToken);
    }

    private static AuditLog Audit(MediGuardDbContext context, TestUser user) => new(context, user, new UserDirectory(context));

    public void Dispose() => _database.Dispose();
}
