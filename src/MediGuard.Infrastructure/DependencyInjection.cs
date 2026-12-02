using MediGuard.Application;
using MediGuard.Infrastructure.Identity;
using MediGuard.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MediGuard.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("MediGuard")
            ?? throw new InvalidOperationException(
                "Connection string 'MediGuard' is not configured. Set it with 'dotnet user-secrets' in MediGuard.Web.");

        services.AddDbContext<MediGuardDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<MediGuardDbContext>());
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.AddScoped<UserAdministration>();

        return services;
    }
}
