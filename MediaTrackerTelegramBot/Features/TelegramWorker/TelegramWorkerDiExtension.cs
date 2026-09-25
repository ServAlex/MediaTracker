using System.Reflection;
using MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;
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
		servicecollection.AddScoped<CallbackDispatcher>();
		servicecollection.AddCallbackHandlers();
	}

	/// <summary>
	/// Adding a button means adding a <see cref="ReplyData"/> variant and a handler class;
	/// nothing here or in the dispatcher needs editing.
	/// </summary>
	private static void AddCallbackHandlers(this IServiceCollection servicecollection)
	{
		var handlers = Assembly.GetExecutingAssembly().GetTypes()
			.Where(t => t is { IsAbstract: false, IsInterface: false } && t.IsAssignableTo(typeof(ICallbackHandler)));

		foreach (var handler in handlers)
			servicecollection.AddScoped(typeof(ICallbackHandler), handler);
	}
}
