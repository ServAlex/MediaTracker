namespace MediaTrackerCore.DB.Entities;

/// <summary>
/// A queued unit of background work, drained by <c>BackgroundJobProcessor</c>.
/// </summary>
/// <remarks>
/// A table rather than Hangfire or Quartz, consistent with the solution-wide minimal-dependency
/// preference. Both duplicate-detection entry points — title creation and a user-triggered sweep —
/// enqueue the same job kinds, so there is no separate batch implementation.
/// </remarks>
public class BackgroundJob
{
    public Guid Id { get; set; }

    public BackgroundJobKind Kind { get; set; }

    /// <summary>Usually a title id. Null for whole-database sweeps.</summary>
    public Guid? TargetId { get; set; }

    public BackgroundJobState State { get; set; } = BackgroundJobState.Pending;

    public int Attempts { get; set; }

    /// <summary>
    /// Earliest time this job may be claimed. Set to now on enqueue, and pushed forward on failure
    /// to implement backoff. A retrying job stays <see cref="BackgroundJobState.Pending"/> so the
    /// enqueue-dedupe index keeps covering it. The processor also sleeps until the earliest such
    /// value rather than polling on a fixed tick.
    /// </summary>
    public DateTime NextAttemptAt { get; set; }

    /// <summary>
    /// Stamped while a worker holds the job. A job whose heartbeat has gone stale is reclaimed.
    /// Without this, a process crash leaves the row in <c>Running</c> forever, and because the
    /// enqueue-dedupe index covers Running, that target could never be enqueued again.
    /// </summary>
    public DateTime? HeartbeatAt { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public string? Error { get; set; }
}
