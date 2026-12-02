using System.Globalization;
using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application.Auditing;

public sealed record AuditEntrySummary(
    long Id, DateTime OccurredAt, string? UserName, int? OrganisationId, string Action, string EntityType, string EntityId, string? Details);

public class AuditLog(IApplicationDbContext db, ICurrentUser currentUser, IUserDirectory users)
{
    public const int MaxPageSize = 100;

    /// <summary>Adds an entry to the current unit of work; it is saved with the change it describes.</summary>
    public void Record(string action, string entityType, object entityId, string? details = null) =>
        RecordFor(currentUser.UserId, currentUser.OrganisationId, action, entityType, entityId, details);

    /// <summary>
    /// For work done on someone's behalf outside their request (e.g. a background review run),
    /// attributed to the user and organisation it was done for.
    /// </summary>
    public void RecordFor(string? userId, int? organisationId, string action, string entityType, object entityId, string? details = null)
    {
        db.AuditEntries.Add(new AuditEntry(
            userId,
            organisationId,
            action,
            entityType,
            Convert.ToString(entityId, CultureInfo.InvariantCulture) ?? "",
            details));
    }

    public async Task<PagedResult<AuditEntrySummary>> SearchAsync(string? action, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Administrator))
            throw new UnauthorizedAccessException("Only administrators can read the audit log.");

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = db.AuditEntries.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(a => a.Action.StartsWith(action.Trim()));

        var total = await query.CountAsync(cancellationToken);
        var entries = await query
            .OrderByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var names = await users.GetDisplayNamesAsync(entries.Select(e => e.UserId).OfType<string>(), cancellationToken);

        var items = entries
            .Select(e => new AuditEntrySummary(
                e.Id, e.OccurredAt, e.UserId is null ? null : names.GetValueOrDefault(e.UserId, e.UserId),
                e.OrganisationId, e.Action, e.EntityType, e.EntityId, e.Details))
            .ToList();

        return new PagedResult<AuditEntrySummary>(items, page, pageSize, total);
    }
}
