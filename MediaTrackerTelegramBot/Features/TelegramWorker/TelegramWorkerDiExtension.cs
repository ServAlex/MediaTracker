using Microsoft.Extensions.DependencyInjection;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public static class TelegramWorkerDiExtension
{
	public static void AddTelegramWorkerFeature(this IServiceCollection servicecollection)
	{
		servicecollection.AddSingleton<TelegramWorker>();
		// scoped: one handler, and one BotContext, per update
		servicecollection.AddScoped<TelegramWorkerUpdateHandler>();
		servicecollection.AddScoped<ReplyMarkupFactory>();
		servicecollection.AddScoped<TitleMessageSender>();
	}	
}
