namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

/// <summary>
/// Wakes the processor when work is enqueued, so the queue is event-driven rather than polled.
/// </summary>
/// <remarks>
/// <para>
/// In-process only. It does not replace the processor's timed wake-ups, which still cover the
/// three cases no enqueue can signal: a retry backoff expiring, a job abandoned by a crashed
/// process, and rows already in the table at startup or written by another replica.
/// </para>
/// <para>
/// Capacity is 1 so a burst of enqueues collapses into a single wake — the processor drains the
/// queue until empty anyway, so extra signals would only cause no-op passes.
/// </para>
/// </remarks>
public sealed class BackgroundJobSignal
{
    private readonly SemaphoreSlim _semaphore = new(0, 1);

    public void Notify()
    {
        try
        {
            _semaphore.Release();
        }
        catch (SemaphoreFullException)
        {
            // Already signalled and not yet consumed — nothing to add.
        }
    }

    /// <summary>Waits for a signal, or for <paramref name="timeout"/> to elapse.</summary>
    public Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        _semaphore.WaitAsync(timeout, cancellationToken);
}
