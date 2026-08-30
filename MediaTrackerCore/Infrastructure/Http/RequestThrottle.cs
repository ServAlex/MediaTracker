namespace MediaTrackerCore.Infrastructure.Http;

/// <summary>
/// Spaces outgoing request starts to stay under a third party's per-minute cap.
/// </summary>
/// <remarks>
/// Deliberately a near-copy of the throttle inside <c>MediaTracker.Ai</c> rather than a shared
/// package. The two gate different services with different limits and lifecycles, and forty lines
/// duplicated is cheaper than a shared-kernel project both must depend on.
/// </remarks>
public sealed class RequestThrottle(int requestsPerMinute)
{
    private readonly TimeSpan _minimumInterval = requestsPerMinute <= 0
        ? TimeSpan.Zero
        : TimeSpan.FromSeconds(60.0 / requestsPerMinute);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset _nextSlot = DateTimeOffset.MinValue;

    public async Task WaitAsync(CancellationToken cancellationToken = default)
    {
        if (_minimumInterval == TimeSpan.Zero) return;

        TimeSpan delay;

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var slot = _nextSlot > now ? _nextSlot : now;
            delay = slot - now;
            _nextSlot = slot + _minimumInterval;
        }
        finally
        {
            _gate.Release();
        }

        if (delay > TimeSpan.Zero)
            await Task.Delay(delay, cancellationToken);
    }

    /// <summary>Pushes queued callers back after a 429, so the process backs off as a whole.</summary>
    public async Task PenaliseAsync(TimeSpan penalty, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var floor = DateTimeOffset.UtcNow + penalty;
            if (floor > _nextSlot) _nextSlot = floor;
        }
        finally
        {
            _gate.Release();
        }
    }
}
