using Microsoft.Extensions.DependencyInjection;

namespace MediaTrackerTelegramBot.Features.Releases;

public static class ReleasesDiExtensions
{
	public static void AddReleases(this IServiceCollection services)
	{
		services.AddSingleton<ForwardQueue>();
		services.AddScoped<ForwardedReleaseHandler>();
		services.AddScoped<ReleaseRegistrar>();
	}
}
