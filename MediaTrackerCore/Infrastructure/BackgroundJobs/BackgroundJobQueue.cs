using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using Microsoft.EntityFrameworkCore;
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

            logger.LogDebug(
                "Skipped duplicate {Kind} enqueue for target {TargetId}; one is already queued.",
                kind, targetId);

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
