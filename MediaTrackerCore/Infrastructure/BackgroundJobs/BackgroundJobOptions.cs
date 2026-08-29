namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

public sealed class BackgroundJobOptions
{
    public const string SectionName = "BackgroundJobs";

    /// <summary>How long to sleep when the queue came back empty.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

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

    /// <summary>Set false to keep the poller dormant (tests, migrations, one-off tooling).</summary>
    public bool Enabled { get; set; } = true;
}
