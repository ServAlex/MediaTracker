using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Features.ExternalIdFeature.ArmServer;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Infrastructure.Http;
using Microsoft.Extensions.Options;
using Refit;

namespace MediaTrackerCore.Features.ExternalIdFeature;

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

        // Shared across resolutions: sequel chains are reused between titles in a franchise, not
        // just between candidates for one title.
        services.AddMemoryCache();

        services.AddHttpClient<IAniListClient, AniListClient>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<ExternalIdOptions>>().Value;
            client.BaseAddress = options.AniListEndpoint;
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        // Generated client, not AddRefitClient: the reflection request builder lives in the
        // Refit.Reflection package, which this solution deliberately does not reference.
        services.AddRefitGeneratedClient<IArmServerApi>()
            .ConfigureHttpClient((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<ExternalIdOptions>>().Value;
                client.BaseAddress = options.ArmServerBaseUrl;
                client.Timeout = TimeSpan.FromSeconds(10);
            });

        services.AddScoped<IExternalIdResolver, ExternalIdResolver>();
        services.AddScoped<ExternalIdApproval>();

        // The slice registers its own handler, so this folder is self-contained and the
        // BackgroundJobs infrastructure never references a feature.
        services.AddBackgroundJobHandler<ResolveExternalIdsHandler>(BackgroundJobKind.ResolveExternalIds);

        return services;
    }
}
