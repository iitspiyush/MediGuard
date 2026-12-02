using System.Diagnostics;
using MediGuard.Application.Reviews;

namespace MediGuard.Web.Infrastructure;

/// <summary>
/// Processes queued catalogue reviews one at a time. The queue lives in the database, so
/// queued runs survive restarts, and runs abandoned by a stopped process are put back in
/// the queue once their lease expires. Several app instances can run this safely: claiming
/// a run is guarded by the review's concurrency token.
/// </summary>
public sealed class CatalogueReviewWorker(
    IServiceScopeFactory scopes, ReviewQueueSignal signal, ILogger<CatalogueReviewWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

    // Far longer than a review takes (seconds for thousands of medicines), so only runs whose
    // process actually stopped are recovered.
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(30);
    private const int MaxAttempts = 3;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RecoverAbandonedAsync(stoppingToken);
                while (await ProcessNextAsync(stoppingToken)) { }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // E.g. the database is unreachable; try again on the next poll.
                logger.LogError(ex, "The catalogue review worker could not reach the queue.");
            }

            try
            {
                await signal.WaitAsync(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task RecoverAbandonedAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var recovered = await scope.ServiceProvider.GetRequiredService<CatalogueReviewProcessor>()
            .RecoverAbandonedAsync(Lease, MaxAttempts, cancellationToken);

        if (recovered > 0)
            logger.LogWarning("Recovered {Count} catalogue review(s) abandoned by a stopped process.", recovered);
    }

    /// <summary>Returns false when the queue is empty.</summary>
    private async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
    {
        int? reviewId;
        await using (var scope = scopes.CreateAsyncScope())
            reviewId = await scope.ServiceProvider.GetRequiredService<CatalogueReviewProcessor>().ClaimNextAsync(cancellationToken);

        if (reviewId is not int id)
            return false;

        var stopwatch = Stopwatch.StartNew();
        try
        {
            // A fresh scope (and DbContext) per run, so a failure cannot leak tracked state.
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<CatalogueReviewProcessor>().RunAsync(id, cancellationToken);
            logger.LogInformation("Catalogue review {ReviewId} completed in {ElapsedMs} ms.", id, stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutting down: the run stays Running and is recovered after its lease.
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Catalogue review {ReviewId} failed after {ElapsedMs} ms.", id, stopwatch.ElapsedMilliseconds);
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<CatalogueReviewProcessor>()
                .FailAsync(id, CatalogueReviewProcessor.UnexpectedFailure, CancellationToken.None);
        }

        return true;
    }
}
