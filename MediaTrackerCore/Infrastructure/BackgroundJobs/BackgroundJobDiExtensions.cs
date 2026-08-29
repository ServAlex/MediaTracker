using MediaTrackerCore.DB.Entities;

namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

public static class BackgroundJobDiExtensions
{
    /// <summary>
    /// Registers the job queue and its processor. Handlers are registered separately by the
    /// feature that owns them, so this folder never references a feature.
    /// </summary>
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services, IConfiguration section)
    {
        services.AddOptions<BackgroundJobOptions>()
            .Bind(section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Singleton: the enqueue side (scoped) signals the processor (singleton) through it.
        services.AddSingleton<BackgroundJobSignal>();

        services.AddScoped<IBackgroundJobQueue, BackgroundJobQueue>();
        services.AddHostedService<BackgroundJobProcessor>();

        return services;
    }

    /// <summary>
    /// Registers a handler for one job kind. Call from the owning feature's own registration
    /// extension so the slice stays self-contained.
    /// </summary>
    public static IServiceCollection AddBackgroundJobHandler<THandler>(
        this IServiceCollection services,
        BackgroundJobKind kind)
        where THandler : class, IBackgroundJobHandler
    {
        // Scoped: each job gets its own CoreContext, from the processor's per-job scope.
        services.AddKeyedScoped<IBackgroundJobHandler, THandler>(kind);
        return services;
    }
}
