using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

/// <summary>
/// Drains the <see cref="BackgroundJob"/> queue, one job at a time.
/// </summary>
/// <remarks>
/// Serial by design. The work is external-API-bound and rate-limited upstream (AniList, and the
/// AI module's own throttle), so concurrency here would buy nothing and complicate claiming.
/// </remarks>
public sealed class BackgroundJobProcessor(
    IServiceScopeFactory scopeFactory,
    IOptions<BackgroundJobOptions> options,
    ILogger<BackgroundJobProcessor> logger) : BackgroundService
{
    private readonly BackgroundJobOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("Background job processing is disabled.");
            return;
        }

        logger.LogInformation("Background job processor started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var claimed = await TryProcessOneAsync(stoppingToken);

                // Only idle when the queue is empty — a backlog drains at full speed.
                if (!claimed)
                    await Task.Delay(_options.PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // A failure out here is infrastructure (the database is down), not a bad job.
                // Back off rather than spinning.
                logger.LogError(ex, "Background job loop failed; retrying after {Delay}.", _options.PollInterval);
                await Task.Delay(_options.PollInterval, stoppingToken);
            }
        }

        logger.LogInformation("Background job processor stopping.");
    }

    private async Task<bool> TryProcessOneAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CoreContext>();

        await ReclaimStaleJobsAsync(context, cancellationToken);

        var job = await ClaimNextAsync(context, cancellationToken);
        if (job is null) return false;

        var handler = scope.ServiceProvider.GetKeyedService<IBackgroundJobHandler>(job.Kind);
        if (handler is null)
        {
            // Phases land incrementally, so an unhandled kind is expected rather than alarming.
            // Park it instead of retrying five times against a handler that does not exist yet.
            logger.LogWarning("No handler registered for job kind {Kind}; parking job {JobId}.", job.Kind, job.Id);
            await CompleteAsync(context, job, $"No handler registered for {job.Kind}.", cancellationToken);
            return true;
        }

        logger.LogInformation(
            "Running {Kind} job {JobId} for target {TargetId} (attempt {Attempt}).",
            job.Kind, job.Id, job.TargetId, job.Attempts);

        try
        {
            await handler.HandleAsync(job, cancellationToken);
            await CompleteAsync(context, job, error: null, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown mid-job: release it so another instance (or the next start) picks it up.
            await ReleaseAsync(context, job, CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{Kind} job {JobId} failed on attempt {Attempt}.", job.Kind, job.Id, job.Attempts);
            await FailAsync(context, job, ex, cancellationToken);
        }

        return true;
    }

    /// <summary>
    /// Claims one due job atomically. <c>FOR UPDATE SKIP LOCKED</c> means several instances can
    /// poll the same table without handing the same job to two workers or blocking each other.
    /// </summary>
    private static async Task<BackgroundJob?> ClaimNextAsync(CoreContext context, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        var jobs = await context.BackgroundJobs
            .FromSql($"""
                UPDATE "BackgroundJobs" AS j
                SET "State"        = 'Running',
                    "Attempts"     = j."Attempts" + 1,
                    "StartedAt"    = COALESCE(j."StartedAt", {now}),
                    "HeartbeatAt"  = {now}
                WHERE j."Id" = (
                    SELECT inner_job."Id"
                    FROM "BackgroundJobs" AS inner_job
                    WHERE inner_job."State" = 'Pending'
                      AND inner_job."NextAttemptAt" <= {now}
                    ORDER BY inner_job."NextAttemptAt", inner_job."CreatedAt"
                    FOR UPDATE SKIP LOCKED
                    LIMIT 1
                )
                RETURNING j.*
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return jobs.FirstOrDefault();
    }

    /// <summary>
    /// Returns jobs abandoned by a crashed process to the queue. Without this they sit in
    /// <c>Running</c> forever and — because the enqueue-dedupe index covers Running — permanently
    /// block their target from being queued again.
    /// </summary>
    private async Task ReclaimStaleJobsAsync(CoreContext context, CancellationToken cancellationToken)
    {
        var cutoff = DateTime.UtcNow - _options.StaleAfter;

        var reclaimed = await context.BackgroundJobs
            .Where(j => j.State == BackgroundJobState.Running && j.HeartbeatAt < cutoff)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(j => j.State, BackgroundJobState.Pending)
                    .SetProperty(j => j.HeartbeatAt, (DateTime?)null)
                    .SetProperty(j => j.NextAttemptAt, DateTime.UtcNow),
                cancellationToken);

        if (reclaimed > 0)
            logger.LogWarning("Reclaimed {Count} stale running job(s).", reclaimed);
    }

    private static Task CompleteAsync(CoreContext context, BackgroundJob job, string? error, CancellationToken cancellationToken) =>
        context.BackgroundJobs
            .Where(j => j.Id == job.Id)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(j => j.State, error is null ? BackgroundJobState.Succeeded : BackgroundJobState.Failed)
                    .SetProperty(j => j.CompletedAt, DateTime.UtcNow)
                    .SetProperty(j => j.HeartbeatAt, (DateTime?)null)
                    .SetProperty(j => j.Error, error),
                cancellationToken);

    private static Task ReleaseAsync(CoreContext context, BackgroundJob job, CancellationToken cancellationToken) =>
        context.BackgroundJobs
            .Where(j => j.Id == job.Id)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(j => j.State, BackgroundJobState.Pending)
                    .SetProperty(j => j.HeartbeatAt, (DateTime?)null)
                    .SetProperty(j => j.NextAttemptAt, DateTime.UtcNow),
                cancellationToken);

    private Task FailAsync(CoreContext context, BackgroundJob job, Exception exception, CancellationToken cancellationToken)
    {
        var exhausted = job.Attempts >= _options.MaxAttempts;
        var message = $"{exception.GetType().Name}: {exception.Message}";

        if (exhausted)
        {
            logger.LogError(
                "{Kind} job {JobId} exhausted {Attempts} attempts; parking as Failed.",
                job.Kind, job.Id, job.Attempts);

            return CompleteAsync(context, job, message, cancellationToken);
        }

        // Stays Pending so the enqueue-dedupe index still covers this target while it waits.
        var delay = TimeSpan.FromTicks(Math.Min(
            _options.BaseRetryDelay.Ticks * (1L << (job.Attempts - 1)),
            _options.MaxRetryDelay.Ticks));

        return context.BackgroundJobs
            .Where(j => j.Id == job.Id)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(j => j.State, BackgroundJobState.Pending)
                    .SetProperty(j => j.HeartbeatAt, (DateTime?)null)
                    .SetProperty(j => j.NextAttemptAt, DateTime.UtcNow + delay)
                    .SetProperty(j => j.Error, message),
                cancellationToken);
    }
}
