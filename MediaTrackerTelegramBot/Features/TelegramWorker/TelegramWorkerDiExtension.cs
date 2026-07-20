using Microsoft.Extensions.DependencyInjection;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public static class TelegramWorkerDiExtension
{
	public static void AddTelegramWorkerFeature(this IServiceCollection servicecollection)
	{
		servicecollection.AddSingleton<TelegramWorker>();
		servicecollection.AddSingleton<TelegramWorkerUpdateHandler>();
	}	
}