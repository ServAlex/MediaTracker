using MediaTrackerCore.DB.Entities;

namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

public interface IBackgroundJobQueue
{
    /// <summary>
    /// Enqueues a job unless an equivalent one is already pending or running, and wakes the
    /// processor.
    /// </summary>
    /// <returns>
    /// The new job, or <see langword="null"/> when one was already queued for this
    /// <paramref name="kind"/>/<paramref name="targetId"/> pair.
    /// </returns>
    Task<BackgroundJob?> EnqueueAsync(
        BackgroundJobKind kind,
        Guid? targetId,
        CancellationToken cancellationToken = default);
}
