namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class StartHandler(CommandMenu menu) : CommandHandler("/start", "Set up the command menu")
{
	// Telegram's own entry point, sent by the client rather than typed.
	public override bool Listed => false;

	public override Task HandleAsync(MessageContext context, CancellationToken ct) =>
		menu.PublishAsync(context.Bot, ct);
}
