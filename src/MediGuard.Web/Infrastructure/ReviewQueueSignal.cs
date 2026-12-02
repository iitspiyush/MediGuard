using MediGuard.Application.Reviews;

namespace MediGuard.Web.Infrastructure;

/// <summary>In-process wake-up for <see cref="CatalogueReviewWorker"/>; the worker also polls, so this only shortens the wait.</summary>
public sealed class ReviewQueueSignal : IReviewQueue
{
    private readonly SemaphoreSlim _signal = new(0, 1);

    public void Notify()
    {
        // At most one pending wake-up is needed; extra notifications are dropped.
        try { _signal.Release(); }
        catch (SemaphoreFullException) { }
    }

    public Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) => _signal.WaitAsync(timeout, cancellationToken);
}
