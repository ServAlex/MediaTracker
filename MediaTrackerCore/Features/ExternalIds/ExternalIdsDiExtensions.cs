using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.ExternalIds.AniList;
using MediaTrackerCore.Features.ExternalIds.ArmServer;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Infrastructure.Http;
using Microsoft.Extensions.Options;
using Refit;

namespace MediaTrackerCore.Features.ExternalIds;

public static class ExternalIdsDiExtensions
{
    public static IServiceCollection AddExternalIds(this IServiceCollection services, IConfiguration section)
    {
        services.AddOptions<ExternalIdOptions>()
            .Bind(section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Singleton and keyed: one gate for AniList across the process. The AI module has its own
        // for OpenRouter; the two limits are unrelated and must not share a gate.
        services.AddSingleton(sp =>
            new RequestThrottle(sp.GetRequiredService<IOptions<ExternalIdOptions>>().Value.AniListRequestsPerMinute));

        services.AddHttpClient<IAniListClient, AniListClient>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<ExternalIdOptions>>().Value;
            client.BaseAddress = options.AniListEndpoint;
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddRefitGeneratedClient<IArmServerApi>()
            .ConfigureHttpClient((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<ExternalIdOptions>>().Value;
                client.BaseAddress = options.ArmServerBaseUrl;
                client.Timeout = TimeSpan.FromSeconds(10);
            });

        services.AddScoped<IExternalIdResolver, ExternalIdResolver>();

        // The slice registers its own handler, so this folder is self-contained and the
        // BackgroundJobs infrastructure never references a feature.
        services.AddBackgroundJobHandler<ResolveExternalIdsHandler>(BackgroundJobKind.ResolveExternalIds);

        return services;
    }
}
