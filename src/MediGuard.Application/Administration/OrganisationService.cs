using MediGuard.Application.Auditing;
using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application.Administration;

public sealed record OrganisationSummary(int Id, string Name, OrganisationType Type, DateTime CreatedAt);

public class OrganisationService(IApplicationDbContext db, ICurrentUser currentUser, AuditLog audit)
{
    public async Task<IReadOnlyList<OrganisationSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Administrator))
            throw new UnauthorizedAccessException("Only administrators can list organisations.");

        return await db.Organisations
            .AsNoTracking()
            .OrderBy(o => o.Name)
            .Select(o => new OrganisationSummary(o.Id, o.Name, o.Type, o.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CreateAsync(string name, OrganisationType type, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Administrator))
            throw new UnauthorizedAccessException("Only administrators can create organisations.");
        if (string.IsNullOrWhiteSpace(name))
            throw new RequestValidationException("Enter the organisation's name.");
        if (await db.Organisations.AnyAsync(o => o.Name == name.Trim(), cancellationToken))
            throw new RequestValidationException($"An organisation called {name.Trim()} already exists.");

        var organisation = new Organisation(name, type);

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Organisations.Add(organisation);
            await db.SaveChangesAsync(token);
            audit.Record("Organisation.Created", nameof(Organisation), organisation.Id, $"{organisation.Name} ({organisation.Type}).");
            await db.SaveChangesAsync(token);
        }, cancellationToken);

        return organisation.Id;
    }
}
