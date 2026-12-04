using MediGuard.Application;
using MediGuard.Domain;
using MediGuard.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediGuard.Infrastructure.Persistence;

public class MediGuardDbContext(DbContextOptions<MediGuardDbContext> options, ICurrentUser currentUser)
    : IdentityDbContext<ApplicationUser>(options), IApplicationDbContext
{
    public DbSet<Organisation> Organisations => Set<Organisation>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<Medicine> Medicines => Set<Medicine>();
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<ScreeningRequest> ScreeningRequests => Set<ScreeningRequest>();
    public DbSet<CatalogueReview> CatalogueReviews => Set<CatalogueReview>();
    public DbSet<LasaPair> LasaPairs => Set<LasaPair>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    // Read by the query filters below. EF evaluates it per query, so each request
    // only ever sees its own organisation's private data.
    private int? CurrentOrganisationId => currentUser.OrganisationId;

    public bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException switch
        {
            SqlException sql => sql.Number is 2601 or 2627,
            // SQLite (used by the tests) is matched by name so Infrastructure need not reference it.
            { } inner when inner.GetType().Name == "SqliteException" => inner.Message.Contains("UNIQUE", StringComparison.Ordinal),
            _ => false
        };

    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default)
    {
        // Retrying execution strategies require user transactions to run inside the strategy.
        var strategy = Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await Database.BeginTransactionAsync(token);
            await work(token);
            await transaction.CommitAsync(token);
        }, cancellationToken);
    }

    public void ClearChangeTracker() => ChangeTracker.Clear();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        ConfigureOrganisations(builder);
        ConfigureCatalogue(builder);
        ConfigureScreening(builder);
        ConfigureReviews(builder);
        ConfigureAudit(builder);
    }

    private static void ConfigureOrganisations(ModelBuilder builder)
    {
        builder.Entity<Organisation>(entity =>
        {
            entity.Property(o => o.Name).HasMaxLength(Organisation.NameMaxLength);
            entity.Property(o => o.Type).HasConversion<string>().HasMaxLength(50);
            entity.HasIndex(o => o.Name).IsUnique();
        });

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.DisplayName).HasMaxLength(ApplicationUser.DisplayNameMaxLength);
            entity.HasOne(u => u.Organisation).WithMany().HasForeignKey(u => u.OrganisationId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private void ConfigureCatalogue(ModelBuilder builder)
    {
        builder.Entity<Ingredient>(entity =>
        {
            entity.Property(i => i.Name).HasMaxLength(Ingredient.NameMaxLength);
            entity.HasIndex(i => i.Name).IsUnique();
        });

        builder.Entity<Medicine>(entity =>
        {
            entity.Property(m => m.BrandName).HasMaxLength(Medicine.BrandNameMaxLength);
            entity.Property(m => m.DosageForm).HasMaxLength(Medicine.DosageFormMaxLength);
            entity.Property(m => m.Manufacturer).HasMaxLength(Medicine.ManufacturerMaxLength);
            entity.Property(m => m.SourceCode).HasMaxLength(Medicine.SourceCodeMaxLength);
            entity.Property(m => m.SourceDescription).HasMaxLength(Medicine.SourceDescriptionMaxLength);
            // One entry per product and form for medicines entered in MediGuard. SQL Server treats
            // NULLs as equal in unique indexes, so this also covers the reference catalogue and missing
            // forms. Medicines from a source dictionary are excluded: the source lists one brand in
            // several strengths, and the same name from several suppliers, as separate products.
            entity.HasIndex(m => new { m.OrganisationId, m.BrandName, m.DosageForm }).IsUnique().HasFilter("[SourceCode] IS NULL");
            // Each source record is loaded once.
            entity.HasIndex(m => m.SourceCode).IsUnique().HasFilter("[SourceCode] IS NOT NULL");

            entity.HasOne<Organisation>().WithMany().HasForeignKey(m => m.OrganisationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ImportBatch>().WithMany().HasForeignKey(m => m.ImportBatchId).OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(m => m.Ingredients).WithOne().HasForeignKey(i => i.MedicineId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(m => m.Ingredients).HasField("_ingredients");

            // Reference medicines (no organisation) are shared; private catalogues are not.
            entity.HasQueryFilter(m => m.OrganisationId == null || m.OrganisationId == CurrentOrganisationId);
        });

        builder.Entity<MedicineIngredient>(entity =>
        {
            entity.HasKey(i => new { i.MedicineId, i.IngredientId });
            entity.Property(i => i.Strength).HasMaxLength(Medicine.StrengthMaxLength);
            entity.HasOne(i => i.Ingredient).WithMany().HasForeignKey(i => i.IngredientId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ImportBatch>(entity =>
        {
            entity.Property(b => b.SourceName).HasMaxLength(ImportBatch.SourceNameMaxLength);
            entity.Property(b => b.FileName).HasMaxLength(ImportBatch.FileNameMaxLength);
            entity.Property(b => b.ImportedByUserId).HasMaxLength(450);
            entity.HasOne<Organisation>().WithMany().HasForeignKey(b => b.OrganisationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasQueryFilter(b => b.OrganisationId == null || b.OrganisationId == CurrentOrganisationId);
        });
    }

    private void ConfigureScreening(ModelBuilder builder)
    {
        builder.Entity<ScreeningRequest>(entity =>
        {
            entity.Property(r => r.ProposedName).HasMaxLength(ScreeningRequest.ProposedNameMaxLength);
            entity.Property(r => r.DosageForm).HasMaxLength(Medicine.DosageFormMaxLength);
            entity.Property(r => r.Strength).HasMaxLength(Medicine.StrengthMaxLength);
            entity.Property(r => r.Notes).HasMaxLength(ScreeningRequest.NotesMaxLength);
            entity.Property(r => r.RequestedByUserId).HasMaxLength(450);
            entity.HasIndex(r => new { r.OrganisationId, r.RequestedAt });

            entity.HasOne<Organisation>().WithMany().HasForeignKey(r => r.OrganisationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(r => r.Matches).WithOne(m => m.ScreeningRequest).HasForeignKey(m => m.ScreeningRequestId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(r => r.Matches).HasField("_matches");

            entity.HasQueryFilter(r => r.OrganisationId == CurrentOrganisationId);
        });

        builder.Entity<ScreeningMatch>(entity =>
        {
            entity.ComplexProperty(m => m.Signals, ConfigureSignals);
            entity.Property(m => m.Assessment).HasConversion<string>().HasMaxLength(50);
            entity.Property(m => m.Version).IsConcurrencyToken();
            entity.HasOne(m => m.Medicine).WithMany().HasForeignKey(m => m.MedicineId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(m => m.Decisions).WithOne(d => d.Match).HasForeignKey(d => d.ScreeningMatchId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(m => m.Decisions).HasField("_decisions");
            entity.HasQueryFilter(m => m.ScreeningRequest!.OrganisationId == CurrentOrganisationId);
        });

        builder.Entity<ScreeningDecision>(entity =>
        {
            entity.Property(d => d.DecidedByUserId).HasMaxLength(450);
            entity.Property(d => d.Outcome).HasConversion<string>().HasMaxLength(50);
            entity.Property(d => d.Comment).HasMaxLength(ScreeningDecision.CommentMaxLength);
            entity.HasQueryFilter(d => d.Match!.ScreeningRequest!.OrganisationId == CurrentOrganisationId);
        });
    }

    private void ConfigureReviews(ModelBuilder builder)
    {
        builder.Entity<CatalogueReview>(entity =>
        {
            entity.Property(r => r.RequestedByUserId).HasMaxLength(450);
            entity.Property(r => r.Status).HasConversion<string>().HasMaxLength(50);
            entity.Property(r => r.FailureReason).HasMaxLength(CatalogueReview.FailureReasonMaxLength);
            entity.Property(r => r.Version).IsConcurrencyToken();
            entity.HasIndex(r => new { r.OrganisationId, r.RequestedAt });
            // The worker looks for the oldest queued run.
            entity.HasIndex(r => new { r.Status, r.RequestedAt });
            entity.HasOne<Organisation>().WithMany().HasForeignKey(r => r.OrganisationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(r => r.Pairs).WithOne().HasForeignKey(p => p.CatalogueReviewId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(r => r.Pairs).HasField("_pairs");
            entity.HasQueryFilter(r => r.OrganisationId == CurrentOrganisationId);
        });

        builder.Entity<LasaPair>(entity =>
        {
            entity.ComplexProperty(p => p.Signals, ConfigureSignals);
            entity.Property(p => p.Status).HasConversion<string>().HasMaxLength(50);
            entity.Property(p => p.Version).IsConcurrencyToken();
            entity.HasIndex(p => new { p.CatalogueReviewId, p.Status });

            entity.HasOne(p => p.FirstMedicine).WithMany().HasForeignKey(p => p.FirstMedicineId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(p => p.SecondMedicine).WithMany().HasForeignKey(p => p.SecondMedicineId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(p => p.Decisions).WithOne(d => d.Pair).HasForeignKey(d => d.LasaPairId).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(p => p.Decisions).HasField("_decisions");

            entity.HasQueryFilter(p => p.OrganisationId == CurrentOrganisationId);
        });

        builder.Entity<ReviewDecision>(entity =>
        {
            entity.Property(d => d.ReviewerUserId).HasMaxLength(450);
            entity.Property(d => d.Outcome).HasConversion<string>().HasMaxLength(50);
            entity.Property(d => d.Comment).HasMaxLength(ReviewDecision.CommentMaxLength);
            entity.Property(d => d.Mitigation).HasMaxLength(ReviewDecision.MitigationMaxLength);
            entity.HasQueryFilter(d => d.Pair!.OrganisationId == CurrentOrganisationId);
        });
    }

    private static void ConfigureAudit(ModelBuilder builder)
    {
        // Not filtered by organisation: only platform administrators can read the audit log.
        builder.Entity<AuditEntry>(entity =>
        {
            entity.Property(a => a.UserId).HasMaxLength(450);
            entity.Property(a => a.Action).HasMaxLength(AuditEntry.ActionMaxLength);
            entity.Property(a => a.EntityType).HasMaxLength(AuditEntry.EntityTypeMaxLength);
            entity.Property(a => a.EntityId).HasMaxLength(AuditEntry.EntityIdMaxLength);
            entity.Property(a => a.Details).HasMaxLength(AuditEntry.DetailsMaxLength);
            entity.HasIndex(a => a.OccurredAt);
        });
    }

    private static void ConfigureSignals(ComplexPropertyBuilder<SimilaritySignals> signals)
    {
        signals.Property(s => s.FirstSoundKey).HasMaxLength(SimilaritySignals.SoundKeyMaxLength);
        signals.Property(s => s.SecondSoundKey).HasMaxLength(SimilaritySignals.SoundKeyMaxLength);
    }
}
