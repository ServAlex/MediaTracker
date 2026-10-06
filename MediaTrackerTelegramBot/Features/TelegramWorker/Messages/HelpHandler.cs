using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>Lists the commands, read from the handlers themselves so a new one cannot be left out.</summary>
public sealed class HelpHandler(IServiceProvider services) : CommandHandler("/help", "List all commands")
{
	public override bool Suggested => true;

	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		// Resolved here rather than injected: this handler is one of them, so asking for them in
		// the constructor would make it depend on itself.
		var commands = services.GetServices<IMessageHandler>()
			.OfType<CommandHandler>()
			.Where(c => c.Listed)
			.OrderBy(c => c.Command, Alphabetical.Comparer)
			.Select(c => c.Usage);

		await context.Bot.SendMessage(context.ChatId, string.Join("\n\n", commands), cancellationToken: ct);
	}
}
