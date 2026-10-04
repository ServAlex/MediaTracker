using MediaTrackerContracts;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class DbInfoHandler(ICoreApi api) : CommandHandler("/dbInfo", "Show database info")
{
	// Dev tooling: listed in /help, kept out of the menu.
	public override bool Suggested => false;

	public override async Task HandleAsync(MessageContext context, CancellationToken ct) =>
		await context.Bot.SendMessage(context.ChatId, await api.GetDbInfo(), cancellationToken: ct);
}
