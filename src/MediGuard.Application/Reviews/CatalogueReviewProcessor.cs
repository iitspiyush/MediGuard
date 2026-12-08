using MediGuard.Application.Auditing;
using MediGuard.Detection;
using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application.Reviews;

public class CatalogueReviewProcessor(IApplicationDbContext db, LasaDetector detector, AuditLog audit)
{
    public const string UnexpectedFailure = "The review could not be completed because of an unexpected error. Request a new review; if it fails again, contact support.";


    public async Task<int?> ClaimNextAsync(CancellationToken cancellationToken = default)
    {
        var review = await db.CatalogueReviews
            .IgnoreQueryFilters()
            .Where(r => r.Status == ReviewRunStatus.Queued)
            .OrderBy(r => r.RequestedAt)
            .ThenBy(r => r.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (review is null)
            return null;

        review.Start();
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return review.Id;
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }
    }

    public async Task RunAsync(int reviewId, CancellationToken cancellationToken = default)
    {
        var review = await db.CatalogueReviews
            .IgnoreQueryFilters()
            .SingleAsync(r => r.Id == reviewId, cancellationToken);

        var catalogue = await DetectionMapping.LoadCatalogueAsync(
            db.Medicines.IgnoreQueryFilters().Where(m => m.OrganisationId == review.OrganisationId && m.WithdrawnAt == null),
            cancellationToken);

        foreach (var pair in detector.FindPairs(catalogue))
            review.AddPair(pair.FirstMedicineId, pair.SecondMedicineId, DetectionMapping.ToSignals(pair.Match), pair.Match.Reasons);

        review.Complete(catalogue.Count);
        audit.RecordFor(review.RequestedByUserId, review.OrganisationId, "Review.Completed", nameof(CatalogueReview), review.Id,
            $"{review.MedicineCount} medicines analysed; {review.Pairs.Count} pairs flagged for review.");

        await db.ExecuteInTransactionAsync(token => db.SaveChangesAsync(token), cancellationToken);
    }

    public async Task FailAsync(int reviewId, string reason, CancellationToken cancellationToken = default)
    {
        var review = await db.CatalogueReviews.IgnoreQueryFilters().SingleAsync(r => r.Id == reviewId, cancellationToken);
        if (!review.IsActive)
            return;

        review.Fail(reason);
        audit.RecordFor(review.RequestedByUserId, review.OrganisationId, "Review.Failed", nameof(CatalogueReview), review.Id, reason);
        await db.SaveChangesAsync(cancellationToken);
    }


    public async Task<int> RecoverAbandonedAsync(TimeSpan lease, int maxAttempts, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - lease;
        var abandoned = await db.CatalogueReviews
            .IgnoreQueryFilters()
            .Where(r => r.Status == ReviewRunStatus.Running && r.StartedAt < cutoff)
            .ToListAsync(cancellationToken);

        foreach (var review in abandoned)
        {
            if (review.Attempts >= maxAttempts)
            {
                review.Fail($"The review was interrupted {review.Attempts} times and was stopped. Request a new review; if it fails again, contact support.");
                audit.RecordFor(review.RequestedByUserId, review.OrganisationId, "Review.Failed", nameof(CatalogueReview), review.Id, review.FailureReason);
            }
            else
            {
                review.Requeue();
            }
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return 0;
        }

        return abandoned.Count;
    }
}
