using MediaTrackerCore.DB.Entities;

namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

/// <summary>
/// Handles one <see cref="BackgroundJobKind"/>. Registered keyed by that kind, from the owning
/// feature slice rather than from here — this folder must never reference a feature.
/// </summary>
/// <remarks>
/// Handlers are resolved from a per-job DI scope, so a scoped <c>CoreContext</c> can be injected
/// directly. Throwing signals failure: the processor records the exception and schedules a retry.
/// Handlers should be idempotent — a job can run twice if one is reclaimed while still alive.
/// </remarks>
public interface IBackgroundJobHandler
{
    Task HandleAsync(BackgroundJob job, CancellationToken cancellationToken);
}
