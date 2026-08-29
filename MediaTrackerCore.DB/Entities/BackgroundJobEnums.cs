namespace MediaTrackerCore.DB.Entities;

public enum BackgroundJobKind
{
    ResolveExternalIds,
    DetectDuplicates
}

public enum BackgroundJobState
{
    /// <summary>Queued, or waiting out a retry backoff. Claimable once <c>NextAttemptAt</c> passes.</summary>
    Pending,

    /// <summary>Claimed by a worker. Reclaimed if the heartbeat goes stale.</summary>
    Running,

    Succeeded,

    /// <summary>Attempts exhausted, or no handler registered. Terminal.</summary>
    Failed
}
