using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

/// <inheritdoc cref="IBackgroundJobQueue"/>
public sealed class BackgroundJobQueue(
    CoreContext context,
    BackgroundJobSignal signal,
    ILogger<BackgroundJobQueue> logger) : IBackgroundJobQueue
{
    /// <summary>Postgres unique-violation SQLSTATE.</summary>
    private const string UniqueViolation = "23505";

    public async Task<BackgroundJob?> EnqueueAsync(
        BackgroundJobKind kind,
        Guid? targetId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var job = new BackgroundJob
        {
            Kind = kind,
            TargetId = targetId,
            State = BackgroundJobState.Pending,
            CreatedAt = now,
            NextAttemptAt = now
        };

        context.BackgroundJobs.Add(job);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateEnqueue(ex))
        {
            // Deduplication is enforced by a partial unique index rather than a read-then-write,
            // so concurrent enqueues collapse correctly instead of racing. Approving an external id
            // and completing a merge can both ask for detection on the same title at once; the
            // second is a no-op, not an error.
            context.Entry(job).State = EntityState.Detached;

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

    private static bool IsDuplicateEnqueue(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: UniqueViolation } postgres &&
        postgres.ConstraintName?.Contains("BackgroundJobs", StringComparison.OrdinalIgnoreCase) == true;
}
