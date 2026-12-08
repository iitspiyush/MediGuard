using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application;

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

    bool IsUniqueConstraintViolation(DbUpdateException exception);

    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default);

    void ClearChangeTracker();
}
