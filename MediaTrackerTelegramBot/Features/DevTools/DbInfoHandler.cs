using MediaTrackerContracts;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.DevTools;

public sealed class DbInfoHandler(ICoreApi api) : CommandHandler("/dbInfo", "Show database info")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct) =>
		await context.Bot.SendMessage(context.ChatId, await api.GetDbInfo(), cancellationToken: ct);
}
