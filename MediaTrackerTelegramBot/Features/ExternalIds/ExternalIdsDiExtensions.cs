using Microsoft.Extensions.DependencyInjection;
using MediaTrackerTelegramBot.Features.ExternalIds.Add;

namespace MediaTrackerTelegramBot.Features.ExternalIds;

public static class ExternalIdsDiExtensions
{
	public static void AddExternalIds(this IServiceCollection services)
	{
		services.AddScoped<TitleAdder>();
	}
}
