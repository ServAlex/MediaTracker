using System.Reflection;
using MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;
using MediaTrackerTelegramBot.Features.TelegramWorker.Forwarded;
using MediaTrackerTelegramBot.Features.TelegramWorker.Inline;
using MediaTrackerTelegramBot.Features.TelegramWorker.Messages;
using Microsoft.Extensions.DependencyInjection;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public static class TelegramWorkerDiExtension
{
	public static void AddTelegramWorkerFeature(this IServiceCollection servicecollection)
	{
		servicecollection.AddSingleton<TelegramWorker>();
		servicecollection.AddSingleton<ForwardQueue>();
		servicecollection.AddHostedService<CallbackDataCacheSweeper>();
		servicecollection.AddSingleton(sp => new UpdateTelemetry(
			sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<UpdateTelemetry>>(),
			UpdateTelemetry.DefaultSlowThreshold));
		// scoped: one handler, and one BotContext, per update
		servicecollection.AddScoped<TelegramWorkerUpdateHandler>();
		servicecollection.AddScoped<ReplyMarkupFactory>();
		servicecollection.AddScoped<TitleMessageSender>();
		servicecollection.AddScoped<TitleListPresenter>();
		servicecollection.AddScoped<TitleDetailsInList>();
		servicecollection.AddScoped<CommandMenu>();
		servicecollection.AddScoped<DuplicateReviewPresenter>();
		servicecollection.AddScoped<VerdictReviewPresenter>();
		servicecollection.AddScoped<CallbackDispatcher>();
		servicecollection.AddScoped<MessageDispatcher>();
		servicecollection.AddScoped<ForwardedReleaseHandler>();
		servicecollection.AddScoped<ReleaseRegistrar>();
		servicecollection.AddScoped<InlineQueryHandler>();
		servicecollection.AddSingleton<BotIdentity>();
		servicecollection.AddScoped<AddTagPrompt>();
		servicecollection.AddScoped<RemoveTagMenu>();

		// A new button or command is a new class and nothing else: neither the dispatchers
		// nor this method need editing.
		servicecollection.AddImplementationsOf<ICallbackHandler>();
		servicecollection.AddImplementationsOf<IMessageHandler>();
	}

	private static void AddImplementationsOf<TService>(this IServiceCollection servicecollection)
	{
		var implementations = Assembly.GetExecutingAssembly().GetTypes()
			.Where(t => t is { IsAbstract: false, IsInterface: false } && t.IsAssignableTo(typeof(TService)));

		foreach (var implementation in implementations)
			servicecollection.AddScoped(typeof(TService), implementation);
	}
}
