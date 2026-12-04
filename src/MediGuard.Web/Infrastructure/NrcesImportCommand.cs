using MediGuard.Application;
using MediGuard.Application.Auditing;
using MediGuard.Application.Catalogue.Nrces;
using MediGuard.Infrastructure.Identity;
using MediGuard.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Web.Infrastructure;

/// <summary>
/// <c>dotnet run --project src/MediGuard.Web -- import-nrces &lt;folder&gt; [--dry-run] [--admin &lt;email&gt;]</c>
/// loads the NRCeS Common Drug Codes for India package into the reference catalogue and exits
/// instead of starting the web server. With --dry-run it reads and checks everything and reports
/// what would change, without writing to the database. The import is recorded against a platform
/// administrator (Seed:AdminEmail unless --admin is given).
/// </summary>
public sealed record NrcesImportCommand(string Folder, bool DryRun, string? AdminEmail)
{
    public const string Name = "import-nrces";

    /// <summary>Null when the arguments are not this command, so the web server starts as usual.</summary>
    public static NrcesImportCommand? Parse(string[] args)
    {
        if (args.Length == 0 || args[0] != Name)
            return null;

        string? folder = null, admin = null;
        var dryRun = false;
        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--dry-run":
                    dryRun = true;
                    break;
                case "--admin" when i + 1 < args.Length:
                    admin = args[++i];
                    break;
                default:
                    if (folder is not null || args[i].StartsWith("--", StringComparison.Ordinal))
                        throw new ArgumentException($"Unexpected argument '{args[i]}'. Usage: {Name} <folder> [--dry-run] [--admin <email>]");
                    folder = args[i];
                    break;
            }
        }

        return folder is null
            ? throw new ArgumentException($"Give the package folder. Usage: {Name} <folder> [--dry-run] [--admin <email>]")
            : new NrcesImportCommand(Path.GetFullPath(folder), dryRun, admin);
    }

    public async Task<int> RunAsync(IServiceProvider services, IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;

        var db = provider.GetRequiredService<MediGuardDbContext>();
        if (db.Database.IsSqlServer() && (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
            return Fail("The database has pending migrations. Start the app once (Database:MigrateOnStartup) or apply them first.");

        var email = AdminEmail ?? configuration["Seed:AdminEmail"];
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = string.IsNullOrWhiteSpace(email) ? null : await userManager.FindByEmailAsync(email);
        if (admin is null || !await userManager.IsInRoleAsync(admin, Roles.Administrator))
            return Fail("Name a platform administrator with --admin <email> (or set Seed:AdminEmail).");

        var user = new CommandUser(admin.Id);
        await using var context = new MediGuardDbContext(provider.GetRequiredService<DbContextOptions<MediGuardDbContext>>(), user);
        var importer = new NrcesImportService(context, user, new AuditLog(context, user, new UserDirectory(context)));

        Console.WriteLine($"Reading {Folder} …");
        NrcesPackage package;
        try
        {
            package = NrcesPackageReader.Read(Folder);
        }
        catch (RequestValidationException exception)
        {
            return Fail(exception.Message);
        }

        Console.WriteLine(DryRun ? "Dry run: checking against the database without changing it …" : "Importing …");
        var started = DateTime.UtcNow;
        var result = await importer.ImportAsync(package, Path.GetFileName(Folder.TrimEnd(Path.DirectorySeparatorChar)), DryRun, cancellationToken);

        Console.WriteLine();
        Console.WriteLine(DryRun ? "DRY RUN: nothing was written." : $"Imported as batch {result.BatchId} in {(DateTime.UtcNow - started).TotalSeconds:N0} s.");
        Console.WriteLine($"  Brand rows read:                        {result.BrandRows,8:N0}");
        Console.WriteLine($"  Rejected rows:                          {result.RejectedRows,8:N0}");
        Console.WriteLine($"  Reference medicines to add / added:     {result.Added,8:N0}");
        Console.WriteLine($"  Changed since the last import:          {result.Updated,8:N0}");
        Console.WriteLine($"  Unchanged:                              {result.Unchanged,8:N0}");
        Console.WriteLine($"  Listed but withdrawn by an administrator:{result.StillWithdrawn,7:N0}");
        Console.WriteLine($"  Withdrawn as no longer listed:          {result.WithdrawnAsMissing,8:N0}");
        Console.WriteLine($"  Non-NRCeS reference medicines withdrawn:{result.DemoWithdrawn,8:N0}");
        Console.WriteLine($"  New ingredients:                        {result.NewIngredients,8:N0}");
        Console.WriteLine();
        Console.WriteLine("Notes on the source data:");
        foreach (var problem in result.Problems)
            Console.WriteLine($"  - {problem}");
        return 0;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        return 1;
    }

    private sealed class CommandUser(string userId) : ICurrentUser
    {
        public string? UserId => userId;
        public int? OrganisationId => null;
        public bool IsInRole(string role) => role == Roles.Administrator;
    }
}
