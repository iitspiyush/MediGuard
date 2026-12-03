using MediGuard.Application;
using MediGuard.Application.Auditing;
using MediGuard.Application.Catalogue;
using MediGuard.Domain;
using MediGuard.Infrastructure.Identity;
using MediGuard.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Web.Infrastructure;

/// <summary>
/// Start-up initialisation for every environment:
/// <list type="bullet">
/// <item>applies migrations when <c>Database:MigrateOnStartup</c> is true (on in Development;
/// production deployments normally apply them as a release step instead);</item>
/// <item>creates the roles and, when <c>Seed:AdminEmail</c> and <c>Seed:AdminPassword</c> are set,
/// the first platform administrator (named by the optional <c>Seed:AdminDisplayName</c>);</item>
/// <item>when <c>Seed:DemoData</c> is true outside Production, demo organisations, users and an
/// illustrative catalogue.</item>
/// </list>
/// Credentials come from configuration (user-secrets or environment variables), never from source code.
/// </summary>
public static class DatabaseSeeder
{
    private const string DemoSource = "MediGuard demo dataset, illustrative and not an official registry";

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, IHostEnvironment environment, ILogger logger)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<MediGuardDbContext>();

        // Migrations target SQL Server; other providers (SQLite in tests) build the schema from the model.
        if (!db.Database.IsSqlServer())
        {
            await db.Database.EnsureCreatedAsync();
        }
        else if (configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            await db.Database.MigrateAsync();
        }
        else if ((await db.Database.GetPendingMigrationsAsync()).Any())
        {
            throw new InvalidOperationException(
                "The database has pending migrations. Apply them (see README, 'Deployment') or set Database:MigrateOnStartup to true.");
        }

        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var seed = configuration.GetSection("Seed");

        var admin = await EnsureAdministratorAsync(userManager, logger, seed);
        if (admin is null && !await userManager.Users.AnyAsync())
            logger.LogWarning("No users exist and Seed:AdminEmail/Seed:AdminPassword are not set, so nobody can sign in.");

        if (!seed.GetValue<bool>("DemoData") || admin is null)
            return;

        // Demo accounts share one known password; they must never exist in production.
        if (environment.IsProduction())
        {
            logger.LogWarning("Seed:DemoData is ignored in Production.");
            return;
        }

        var demoPassword = seed["DemoPassword"];
        if (string.IsNullOrWhiteSpace(demoPassword))
        {
            logger.LogWarning("Seed:DemoData is on but Seed:DemoPassword is not set; demo users were not created.");
            return;
        }

        var acme = await EnsureOrganisationAsync(db, "Acme Pharmaceuticals", OrganisationType.PharmaceuticalCompany);
        var zenith = await EnsureOrganisationAsync(db, "Zenith Lifesciences", OrganisationType.PharmaceuticalCompany);
        var city = await EnsureOrganisationAsync(db, "City General Hospital", OrganisationType.Hospital);

        await EnsureUserAsync(userManager, logger, "screener@acme-pharma.test", demoPassword, "Asha Menon", acme.Id, Roles.BrandScreener);
        await EnsureUserAsync(userManager, logger, "screener@zenith-pharma.test", demoPassword, "Zubin Shah", zenith.Id, Roles.BrandScreener);
        var pharmacist = await EnsureUserAsync(userManager, logger, "pharmacist@cityhospital.test", demoPassword, "Chitra Rao", city.Id, Roles.Pharmacist);
        await EnsureUserAsync(userManager, logger, "reviewer@cityhospital.test", demoPassword, "Dr. Vikram Iyer", city.Id, Roles.Reviewer);

        var options = provider.GetRequiredService<DbContextOptions<MediGuardDbContext>>();
        await ImportIfEmptyAsync(options, new SeedUser(admin.Id, null, Roles.Administrator), "reference-catalogue.csv", logger);
        await ImportIfEmptyAsync(options, new SeedUser(pharmacist!.Id, city.Id, Roles.Pharmacist), "city-hospital-catalogue.csv", logger);
    }

    /// <summary>
    /// The platform administrator is identified by <c>Seed:AdminEmail</c>; <c>Seed:AdminDisplayName</c>
    /// (optional) is the name shown in the interface and is kept in step with configuration.
    /// Only the first administrator is created this way: if another administrator already exists,
    /// changing the configured email does not create a second one.
    /// </summary>
    private static async Task<ApplicationUser?> EnsureAdministratorAsync(
        UserManager<ApplicationUser> userManager, ILogger logger, IConfigurationSection seed)
    {
        var email = seed["AdminEmail"];
        if (string.IsNullOrWhiteSpace(email))
            return null;

        var displayName = string.IsNullOrWhiteSpace(seed["AdminDisplayName"]) ? null : seed["AdminDisplayName"]!.Trim();
        if (displayName?.Length > ApplicationUser.DisplayNameMaxLength)
            throw new InvalidOperationException($"Seed:AdminDisplayName must be at most {ApplicationUser.DisplayNameMaxLength} characters.");
        var admin = await userManager.FindByEmailAsync(email);

        if (admin is null)
        {
            var existing = await userManager.GetUsersInRoleAsync(Roles.Administrator);
            if (existing.Count > 0)
            {
                logger.LogWarning(
                    "Seed:AdminEmail {Email} has no account, but an administrator already exists, so no second administrator was created. " +
                    "To change the administrator's email, update the existing account instead (see README, 'Administrator account').",
                    email);
                return existing[0];
            }

            return await EnsureUserAsync(userManager, logger, email, seed["AdminPassword"], displayName ?? "Platform Administrator", null, Roles.Administrator);
        }

        if (displayName is not null && admin.DisplayName != displayName)
        {
            admin.DisplayName = displayName;
            var result = await userManager.UpdateAsync(admin);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Could not update the administrator's name: {string.Join("; ", result.Errors.Select(e => e.Description))}");
            logger.LogInformation("The administrator's display name was updated from Seed:AdminDisplayName.");
        }

        return admin;
    }

    private static async Task<ApplicationUser?> EnsureUserAsync(
        UserManager<ApplicationUser> userManager, ILogger logger, string? email, string? password,
        string displayName, int? organisationId, string role)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        var user = await userManager.FindByEmailAsync(email);
        if (user is not null)
            return user;

        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No password configured for seed user {Email}; it was not created.", email);
            return null;
        }

        user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = displayName,
            OrganisationId = organisationId
        };

        var result = await userManager.CreateAsync(user, password);
        if (result.Succeeded)
            result = await userManager.AddToRoleAsync(user, role);

        if (!result.Succeeded)
            throw new InvalidOperationException($"Could not seed {email}: {string.Join("; ", result.Errors.Select(e => e.Description))}");

        return user;
    }

    private static async Task<Organisation> EnsureOrganisationAsync(MediGuardDbContext db, string name, OrganisationType type)
    {
        var organisation = await db.Organisations.SingleOrDefaultAsync(o => o.Name == name);
        if (organisation is not null)
            return organisation;

        organisation = new Organisation(name, type);
        db.Organisations.Add(organisation);
        await db.SaveChangesAsync();
        return organisation;
    }

    private static async Task ImportIfEmptyAsync(DbContextOptions<MediGuardDbContext> options, SeedUser user, string fileName, ILogger logger)
    {
        await using var db = new MediGuardDbContext(options, user);

        var alreadyLoaded = await db.Medicines.AnyAsync(m => m.OrganisationId == user.OrganisationId);
        if (alreadyLoaded)
            return;

        var path = Path.Combine(AppContext.BaseDirectory, "SeedData", fileName);
        await using var file = File.OpenRead(path);

        var catalogue = new CatalogueService(db, user, new AuditLog(db, user, new UserDirectory(db)));
        var summary = await catalogue.ImportCsvAsync(file, fileName, DemoSource);

        logger.LogInformation("Seeded {Count} medicines from {File} ({Rejected} rejected).", summary.ImportedCount, fileName, summary.RejectedCount);
    }

    private sealed class SeedUser(string userId, int? organisationId, string role) : ICurrentUser
    {
        public string? UserId => userId;
        public int? OrganisationId => organisationId;
        public bool IsInRole(string r) => r == role;
    }
}
