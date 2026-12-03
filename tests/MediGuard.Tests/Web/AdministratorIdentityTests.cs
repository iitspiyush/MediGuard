using MediGuard.Application;
using MediGuard.Infrastructure.Identity;
using MediGuard.Tests.Support;
using MediGuard.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediGuard.Tests.Web;

/// <summary>The platform administrator's identity comes from configuration and is never duplicated.</summary>
public class AdministratorIdentityTests(MediGuardWebFactory factory) : IClassFixture<MediGuardWebFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    private Task SeedAsync(Dictionary<string, string?> settings) =>
        DatabaseSeeder.SeedAsync(
            factory.Services,
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            factory.Services.GetRequiredService<IHostEnvironment>(),
            NullLogger.Instance);

    private async Task<IList<ApplicationUser>> AdministratorsAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().GetUsersInRoleAsync(Roles.Administrator);
    }

    [Fact]
    public async Task Changing_the_configured_email_does_not_create_a_second_administrator()
    {
        await SeedAsync(new()
        {
            ["Seed:AdminEmail"] = "new-admin@mediguard.test",
            ["Seed:AdminPassword"] = MediGuardWebFactory.Password
        });

        var administrators = await AdministratorsAsync();
        Assert.Equal(MediGuardWebFactory.AdminEmail, Assert.Single(administrators).Email);
    }

    [Fact]
    public async Task The_administrators_name_follows_configuration_and_is_shown_after_sign_in()
    {
        await SeedAsync(new()
        {
            ["Seed:AdminEmail"] = MediGuardWebFactory.AdminEmail,
            ["Seed:AdminDisplayName"] = "Meera Kulkarni"
        });

        Assert.Equal("Meera Kulkarni", Assert.Single(await AdministratorsAsync()).DisplayName);

        var admin = await factory.SignInAsync(MediGuardWebFactory.AdminEmail);
        var dashboard = await admin.GetStringAsync("/", _ct);
        Assert.Contains("Meera Kulkarni", dashboard);
        Assert.Contains($"data-profile-email>{MediGuardWebFactory.AdminEmail}<", dashboard);
    }
}
