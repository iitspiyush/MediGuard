using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application;

/// <summary>
/// The persistence surface application services work against. Implemented by the
/// EF Core context in Infrastructure, which also applies organisation data isolation.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Organisation> Organisations { get; }
    DbSet<Ingredient> Ingredients { get; }
    DbSet<Medicine> Medicines { get; }
    DbSet<ImportBatch> ImportBatches { get; }
    DbSet<ScreeningRequest> ScreeningRequests { get; }
    DbSet<CatalogueReview> CatalogueReviews { get; }
    DbSet<LasaPair> LasaPairs { get; }
    DbSet<AuditEntry> AuditEntries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>True when a save failed because a unique index (e.g. a duplicate catalogue entry) was violated.</summary>
    bool IsUniqueConstraintViolation(DbUpdateException exception);

    /// <summary>
    /// Runs work that saves more than once (e.g. a record, then its audit entry, which
    /// needs the generated id) as one atomic unit.
    /// </summary>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default);

    /// <summary>Stops tracking every loaded entity, so a long bulk load does not slow down as it grows.</summary>
    void ClearChangeTracker();
}
