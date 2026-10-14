using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using MediaTrackerTelegramBot.Features.Duplicates;
using MediaTrackerTelegramBot.Features.Duplicates.Verdicts;
using MediaTrackerTelegramBot.Features.Inline;
using MediaTrackerTelegramBot.Features.Releases;
using MediaTrackerTelegramBot.Features.Titles;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Features.Titles.Lists;
using MediaTrackerTelegramBot.Features.Titles.Tags;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using MediaTrackerTelegramBot.Messaging.Commands;
using MediaTrackerTelegramBot.Messaging.Updates;

namespace MediaTrackerTelegramBot.Messaging;

public static class TelegramWorkerDiExtension
{
	public static void AddTelegramWorkerFeature(this IServiceCollection servicecollection)
	{
		servicecollection.AddSingleton<ForwardQueue>();
		servicecollection.AddHostedService<CallbackDataCacheSweeper>();
		servicecollection.AddSingleton(sp => new UpdateTelemetry(
			sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<UpdateTelemetry>>(),
			UpdateTelemetry.DefaultSlowThreshold));
		// scoped: one handler, and one BotContext, per update
		servicecollection.AddScoped<TelegramWorkerUpdateHandler>();
		servicecollection.AddScoped<Keyboards>();
		servicecollection.AddScoped<TitleDetailsView>();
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
