using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class StartHandler(CommandMenu menu) : CommandHandler("/start", "Set up the command menu")
{
	// Telegram's own entry point, sent by the client rather than typed.
	public override bool Listed => false;

	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		await menu.PublishAsync(context.Bot, ct);
		await context.Bot.SendMessage(context.ChatId, "Command menu updated: type / to see it", cancellationToken: ct);
	}
}
