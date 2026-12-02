using MediGuard.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MediGuard.Web.Infrastructure;

/// <summary>Healthy when the database is reachable and has the MediGuard schema.</summary>
public sealed class DatabaseHealthCheck(MediGuardDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            // A real query, so a reachable server with a missing or broken schema is unhealthy too.
            await db.Organisations.AsNoTracking().Select(o => o.Id).FirstOrDefaultAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            // The exception is logged by the health check service; the response stays generic.
            return HealthCheckResult.Unhealthy("The database is unavailable.", ex);
        }
    }
}
