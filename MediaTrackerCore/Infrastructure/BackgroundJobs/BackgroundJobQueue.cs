using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

/// <inheritdoc cref="IBackgroundJobQueue"/>
public sealed class BackgroundJobQueue(
    CoreContext context,
    BackgroundJobSignal signal,
    ILogger<BackgroundJobQueue> logger) : IBackgroundJobQueue
{
    /// <remarks>
    /// Writes in SQL of its own rather than through the context, so callers save their own changes
    /// first: nothing they left pending goes with it.
    /// </remarks>
    public async Task<BackgroundJob?> EnqueueAsync(
        BackgroundJobKind kind,
        Guid? targetId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var job = new BackgroundJob
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            TargetId = targetId,
            State = BackgroundJobState.Pending,
            CreatedAt = now,
            NextAttemptAt = now
        };

        // Deduplication is enforced by a partial unique index rather than a read-then-write, so
        // concurrent enqueues collapse correctly instead of racing. Approving an external id and
        // completing a merge can both ask for detection on the same title at once; the second is a
        // no-op, not an error — skipped in SQL, so nothing logs a failure for it.
        var inserted = await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "BackgroundJobs" ("Id", "Kind", "TargetId", "State", "Attempts", "NextAttemptAt", "RequeueRequested", "CreatedAt")
            VALUES ({job.Id}, {kind.ToString()}, {targetId}, {nameof(BackgroundJobState.Pending)}, 0, {now}, false, {now})
            ON CONFLICT ("Kind", "TargetId") WHERE "State" IN ('Pending', 'Running') AND "TargetId" IS NOT NULL
            DO NOTHING
            """, cancellationToken);

        if (inserted == 0)
        {
            // A job already exists for this target. Which state it is in changes what we must do:
            //
            //   Pending  — it has not read anything yet, so it will see our change. Nothing to do.
            //   Running  — it loaded its data at claim time and cannot see our change. Mark it so
            //              the processor re-runs it on completion, or the change is lost outright.
            var markedDirty = await context.BackgroundJobs
                .Where(j => j.Kind == kind
                            && j.TargetId == targetId
                            && j.State == BackgroundJobState.Running)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(j => j.RequeueRequested, true),
                    cancellationToken);

            if (markedDirty > 0)
            {
                logger.LogDebug(
                    "{Kind} for target {TargetId} is mid-flight; flagged for a re-run.",
                    kind, targetId);
            }
            else
            {
                logger.LogDebug(
                    "Skipped duplicate {Kind} enqueue for target {TargetId}; one is already pending.",
                    kind, targetId);
            }

            return null;
        }

        // Wake the processor rather than letting it discover this on a tick.
        signal.Notify();

        return job;
    }
}
