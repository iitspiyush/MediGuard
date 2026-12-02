namespace MediGuard.Application.Reviews;

/// <summary>
/// Wakes the background worker when a review is queued. The queue itself is the
/// database (reviews in the Queued state), so a missed notification only delays a run.
/// </summary>
public interface IReviewQueue
{
    void Notify();
}
