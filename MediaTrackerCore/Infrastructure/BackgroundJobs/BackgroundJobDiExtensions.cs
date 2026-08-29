using MediaTrackerCore.DB.Entities;

namespace MediaTrackerCore.Infrastructure.BackgroundJobs;

public static class BackgroundJobDiExtensions
{
    /// <summary>
    /// Registers the job queue and its processor. Handlers are registered separately with
    /// <see cref="AddBackgroundJobHandler{THandler}"/> as each phase lands.
    /// </summary>
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services, IConfiguration section)
    {
        services.AddOptions<BackgroundJobOptions>()
            .Bind(section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<IBackgroundJobQueue, BackgroundJobQueue>();
        services.AddHostedService<BackgroundJobProcessor>();

        return services;
    }

    public static IServiceCollection AddBackgroundJobHandler<THandler>(
        this IServiceCollection services,
        BackgroundJobKind kind)
        where THandler : class, IBackgroundJobHandler
    {
        // Scoped: handlers get their own CoreContext per job, resolved from the processor's scope.
        services.AddKeyedScoped<IBackgroundJobHandler, THandler>(kind);
        return services;
    }
}
