namespace MediaTrackerCore.DB.Entities;

/// <summary>
/// A queued unit of background work, drained by a <c>BackgroundService</c> poller.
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

    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public string? Error { get; set; }
}
