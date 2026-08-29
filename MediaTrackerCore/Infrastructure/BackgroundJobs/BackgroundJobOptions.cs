namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

public sealed class BackgroundJobOptions
{
    public const string SectionName = "BackgroundJobs";

    /// <summary>
    /// Longest the processor sleeps with nothing due. This is a backstop, not the normal path:
    /// an enqueue wakes it immediately, and a pending retry wakes it exactly when due. It only
    /// matters for work this process never saw — rows written by another replica, or left behind
    /// by a crash.
    /// </summary>
    public TimeSpan MaxIdleInterval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Attempts before a job is parked as <c>Failed</c>.</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>First retry delay. Doubles per attempt.</summary>
    public TimeSpan BaseRetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// A <c>Running</c> job whose heartbeat is older than this is presumed abandoned and reclaimed.
    /// Must comfortably exceed the longest expected job duration, or a slow job gets run twice.
    /// </summary>
    public TimeSpan StaleAfter { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How often to sweep for abandoned jobs. Independent of the wake cycle — nothing signals a
    /// crash, but it also does not need checking every time the processor wakes.
    /// </summary>
    public TimeSpan StaleSweepInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Set false to keep the poller dormant (tests, migrations, one-off tooling).</summary>
    public bool Enabled { get; set; } = true;
}
