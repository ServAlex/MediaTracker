using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;

namespace MediaTrackerCore.Features.ExternalIdFeature;

/// <summary>
/// Runs <see cref="IExternalIdResolver"/> for one title, then hands off to duplicate detection.
/// </summary>
/// <remarks>
/// Idempotent, as every handler must be: a job can run twice if one is reclaimed while still
/// alive. Re-resolving an unapproved title simply recomputes the same answer.
/// </remarks>
public sealed class ResolveExternalIdsHandler(
    IExternalIdResolver resolver,
    IBackgroundJobQueue queue,
    ILogger<ResolveExternalIdsHandler> logger) : IBackgroundJobHandler
{
    public async Task HandleAsync(BackgroundJob job, CancellationToken cancellationToken)
    {
        if (job.TargetId is not { } titleId)
        {
            logger.LogWarning("ResolveExternalIds job {JobId} has no target title.", job.Id);
            return;
        }

        await resolver.ResolveAsync(titleId, cancellationToken);

        // Detection runs whatever the resolution outcome. An unresolved title still has names,
        // years and parsed seasons to match on — resolution improves detection, it does not gate it.
        await queue.EnqueueAsync(BackgroundJobKind.DetectDuplicates, titleId, cancellationToken);
    }
}
