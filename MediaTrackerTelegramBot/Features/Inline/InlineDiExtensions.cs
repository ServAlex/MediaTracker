using Microsoft.Extensions.DependencyInjection;

namespace MediaTrackerTelegramBot.Features.Inline;

public static class InlineDiExtensions
{
	public static void AddInline(this IServiceCollection services)
	{
		services.AddSingleton<BotIdentity>();
		services.AddScoped<InlineQueryHandler>();
	}
}
