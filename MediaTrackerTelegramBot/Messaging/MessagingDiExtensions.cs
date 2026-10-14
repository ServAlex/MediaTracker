using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using MediaTrackerTelegramBot.Messaging.Commands;
using MediaTrackerTelegramBot.Messaging.Updates;

namespace MediaTrackerTelegramBot.Messaging;

public static class MessagingDiExtensions
{
	/// <summary>How updates arrive and replies go out, and every handler found in the assembly.</summary>
	public static void AddMessaging(this IServiceCollection services)
	{
		services.AddHostedService<CallbackDataCacheSweeper>();
		services.AddSingleton(sp => new UpdateTelemetry(
			sp.GetRequiredService<ILogger<UpdateTelemetry>>(),
			UpdateTelemetry.DefaultSlowThreshold));
		// scoped: one handler, and one BotContext, per update
		services.AddScoped<TelegramWorkerUpdateHandler>();
		services.AddScoped<Keyboards>();
		services.AddScoped<CommandMenu>();
		services.AddScoped<CallbackDispatcher>();
		services.AddScoped<MessageDispatcher>();

		// A new button or command is a new class and nothing else: neither the dispatchers
		// nor this method need editing.
		services.AddImplementationsOf<ICallbackHandler>();
		services.AddImplementationsOf<IMessageHandler>();
	}

	private static void AddImplementationsOf<TService>(this IServiceCollection services)
	{
		var implementations = Assembly.GetExecutingAssembly().GetTypes()
			.Where(t => t is { IsAbstract: false, IsInterface: false } && t.IsAssignableTo(typeof(TService)));

		foreach (var implementation in implementations)
			services.AddScoped(typeof(TService), implementation);
	}
}
