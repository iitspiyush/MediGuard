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
}
