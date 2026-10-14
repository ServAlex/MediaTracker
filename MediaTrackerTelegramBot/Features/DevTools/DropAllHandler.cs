using MediaTrackerContracts;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.DevTools;

public sealed class DropAllHandler(ICoreApi api) : CommandHandler("/dropAll", "Delete every title and what is kept about them")
{
	// Deletes every title; not something to advertise.
	public override bool Listed => false;

	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		await api.ResetDatabase();
		await context.Bot.SendMessage(context.ChatId, "Every title deleted, with its duplicates, verdicts, merges, notifications and jobs", cancellationToken: ct);
	}
}
