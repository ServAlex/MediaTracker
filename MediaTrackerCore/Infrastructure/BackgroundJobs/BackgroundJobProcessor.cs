using System.Diagnostics;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

/// <summary>
/// Drains the <see cref="BackgroundJob"/> queue, one job at a time.
/// </summary>
/// <remarks>
/// <para>
/// <b>Event-driven, not polled.</b> Each cycle drains everything due, then sleeps until either an
/// enqueue signals it or the next scheduled job falls due — computed from the earliest
/// <c>NextAttemptAt</c>, so a 30-second backoff wakes it in 30 seconds, not on a fixed tick. With
/// an empty queue and nothing scheduled it sleeps for <c>MaxIdleInterval</c>, which exists only to
/// catch work this process never saw: rows left by a crash, or written by another replica.
/// </para>
/// <para>
/// Serial by design. The work is external-API-bound and rate-limited upstream (AniList, and the AI
/// module's own throttle), so concurrency here would buy nothing and complicate claiming.
/// </para>
/// </remarks>
public sealed class BackgroundJobProcessor(
    IServiceScopeFactory scopeFactory,
    BackgroundJobSignal signal,
    IOptions<BackgroundJobOptions> options,
    ILogger<BackgroundJobProcessor> logger) : BackgroundService
{
    /// <summary>One span per job run, so a slow resolution or detection is a trace of its own.</summary>
    public const string ActivitySourceName = "MediaTrackerCore.BackgroundJobs";

    private static readonly ActivitySource Activities = new(ActivitySourceName);

    private readonly BackgroundJobOptions _options = options.Value;
    private DateTime _nextStaleSweep = DateTime.MinValue;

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
            TimeSpan idleFor;

            try
            {
                await SweepStaleJobsIfDueAsync(stoppingToken);

                // Drain: keep going while there is work, so a backlog clears at full speed.
                while (await TryProcessOneAsync(stoppingToken)) { }

                idleFor = await TimeUntilNextDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Reaching here now means claiming or the stale sweep failed — i.e. the database
                // is unreachable. Per-job failures are handled inside TryProcessOneAsync and
                // recorded on the row.
                logger.LogError(ex, "Background job loop failed; retrying shortly.");
                idleFor = _options.MaxIdleInterval;
            }

            try
            {
                // Returns early if something is enqueued in the meantime.
                await signal.WaitAsync(idleFor, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        logger.LogInformation("Background job processor stopping.");
    }

    /// <summary>
    /// How long until something needs doing: the earliest pending <c>NextAttemptAt</c>, capped at
    /// <c>MaxIdleInterval</c>. Nothing pending means sleep the full cap.
    /// </summary>
    private async Task<TimeSpan> TimeUntilNextDueAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CoreContext>();

        var earliest = await context.BackgroundJobs
            .Where(j => j.State == BackgroundJobState.Pending)
            .MinAsync(j => (DateTime?)j.NextAttemptAt, cancellationToken);

        if (earliest is null) return _options.MaxIdleInterval;

        var delay = earliest.Value - DateTime.UtcNow;

        if (delay <= TimeSpan.Zero) return TimeSpan.Zero;
        return delay < _options.MaxIdleInterval ? delay : _options.MaxIdleInterval;
    }

    private async Task<bool> TryProcessOneAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CoreContext>();

        var job = await ClaimNextAsync(context, cancellationToken);
        if (job is null) return false;

        using var activity = Activities.StartActivity($"job {job.Kind}");
        activity?.SetTag("job.id", job.Id);
        activity?.SetTag("job.target", job.TargetId);
        activity?.SetTag("job.attempt", job.Attempts);

        logger.LogInformation(
            "Running {Kind} job {JobId} for target {TargetId} (attempt {Attempt}).",
            job.Kind, job.Id, job.TargetId, job.Attempts);

        try
        {
            // Resolution is inside the try deliberately. Constructing a handler pulls its whole
            // dependency graph, and anything wrong there — an unregistered client, options that
            // fail validation — throws here. Outside the try that exception escaped to the loop's
            // catch, leaving the job stuck in Running with nothing written to explain why.
            var handler = scope.ServiceProvider.GetKeyedService<IBackgroundJobHandler>(job.Kind);

            if (handler is null)
            {
                // Phases land incrementally, so an unhandled kind is expected rather than alarming.
                // Park it instead of retrying against a handler that does not exist yet.
                logger.LogWarning("No handler registered for job kind {Kind}; parking job {JobId}.", job.Kind, job.Id);
                await FinishAsync(context, job, $"No handler registered for {job.Kind}.", cancellationToken);
                return true;
            }

            await handler.HandleAsync(job, cancellationToken);
            await FinishOrRequeueAsync(context, job, cancellationToken);

            logger.LogInformation("Completed {Kind} job {JobId}.", job.Kind, job.Id);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown mid-job: release it so the next start picks it up immediately.
            await ReleaseAsync(context, job, CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            logger.LogError(ex, "{Kind} job {JobId} failed on attempt {Attempt}.", job.Kind, job.Id, job.Attempts);

            // Best-effort: if the database is the thing that broke, this write fails too and the
            // stale sweep reclaims the job. Never let bookkeeping mask the original error.
            try
            {
                await ScheduleRetryAsync(context, job, ex, cancellationToken);
            }
            catch (Exception bookkeeping)
            {
                logger.LogError(bookkeeping, "Could not record failure for job {JobId}.", job.Id);
            }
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

        var claimed = await context.BackgroundJobs
            .FromSql($"""
                UPDATE "BackgroundJobs" AS j
                SET "State"            = 'Running',
                    "Attempts"         = j."Attempts" + 1,
                    "StartedAt"        = COALESCE(j."StartedAt", {now}),
                    "HeartbeatAt"      = {now},
                    -- Cleared on claim: anything flagged from here on happened after this run
                    -- read its data, and therefore still needs a re-run.
                    "RequeueRequested" = false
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

        return claimed.FirstOrDefault();
    }

    /// <summary>
    /// Returns jobs abandoned by a crashed process to the queue. Nothing signals a crash, so this
    /// is the one genuinely time-driven part — but it runs on its own slow cadence rather than on
    /// every wake. Not optional: the enqueue-dedupe index covers <c>Running</c>, so an abandoned
    /// job would otherwise block its target from ever being queued again.
    /// </summary>
    private async Task SweepStaleJobsIfDueAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        if (now < _nextStaleSweep) return;

        _nextStaleSweep = now + _options.StaleSweepInterval;

        using var scope = scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CoreContext>();

        var cutoff = now - _options.StaleAfter;

        var reclaimed = await context.BackgroundJobs
            .Where(j => j.State == BackgroundJobState.Running && j.HeartbeatAt < cutoff)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(j => j.State, BackgroundJobState.Pending)
                    .SetProperty(j => j.HeartbeatAt, (DateTime?)null)
                    .SetProperty(j => j.NextAttemptAt, now),
                cancellationToken);

        if (reclaimed > 0)
            logger.LogWarning("Reclaimed {Count} stale running job(s).", reclaimed);
    }

    /// <summary>
    /// Completes a successful job — unless something asked for it again while it was running, in
    /// which case it goes straight back to <c>Pending</c> with a fresh attempt count.
    /// </summary>
    /// <remarks>
    /// The conditional lives in the UPDATE rather than in a read-then-write so the flag cannot be
    /// set in the window between reading and writing it.
    /// </remarks>
    private Task FinishOrRequeueAsync(CoreContext context, BackgroundJob job, CancellationToken cancellationToken) =>
        context.BackgroundJobs
            .Where(j => j.Id == job.Id)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(j => j.State, j => j.RequeueRequested
                        ? BackgroundJobState.Pending
                        : BackgroundJobState.Succeeded)
                    .SetProperty(j => j.Attempts, j => j.RequeueRequested ? 0 : j.Attempts)
                    .SetProperty(j => j.NextAttemptAt, j => j.RequeueRequested ? DateTime.UtcNow : j.NextAttemptAt)
                    .SetProperty(j => j.CompletedAt, j => j.RequeueRequested ? null : DateTime.UtcNow)
                    .SetProperty(j => j.RequeueRequested, false)
                    .SetProperty(j => j.HeartbeatAt, (DateTime?)null)
                    .SetProperty(j => j.Error, (string?)null),
                cancellationToken);

    private static Task FinishAsync(CoreContext context, BackgroundJob job, string? error, CancellationToken cancellationToken) =>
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

    private Task ScheduleRetryAsync(CoreContext context, BackgroundJob job, Exception exception, CancellationToken cancellationToken)
    {
        var message = $"{exception.GetType().Name}: {exception.Message}";

        if (job.Attempts >= _options.MaxAttempts)
        {
            logger.LogError(
                "{Kind} job {JobId} exhausted {Attempts} attempts; parking as Failed.",
                job.Kind, job.Id, job.Attempts);

            return FinishAsync(context, job, message, cancellationToken);
        }

        // Stays Pending so the enqueue-dedupe index still covers this target while it waits, and
        // so the next wake-up is computed from its NextAttemptAt.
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
