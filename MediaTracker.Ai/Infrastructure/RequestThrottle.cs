namespace MediaTracker.Ai.Infrastructure;

/// <summary>
/// Spaces request starts to stay under OpenRouter's per-minute cap. Free models draw on one
/// <c>free-models-per-min</c> budget across the whole account, so this is registered once for the
/// module rather than once per client.
/// </summary>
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
        {
            using var wait = AiTelemetry.Activities.StartActivity("rate limit wait");
            wait?.SetTag("wait_ms", (long)delay.TotalMilliseconds);
            await Task.Delay(delay, cancellationToken);
        }
    }

    /// <summary>
    /// Called after a 429. Pushes every queued caller back so the whole module backs off together
    /// rather than each call rediscovering the limit on its own.
    /// </summary>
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
