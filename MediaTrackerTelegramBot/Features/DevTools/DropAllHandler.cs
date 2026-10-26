using MediaTrackerContracts;
using Telegram.Bot;
using MediaTrackerTelegramBot.Features.Releases;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.DevTools;

public sealed class DropAllHandler(ICoreApi api, ForwardQueue forwards)
	: CommandHandler("/dropAll", "Delete every title and what is kept about them")
{
	// Deletes every title; not something to advertise.
	public override bool Listed => false;

	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		// First, or the forwards still queued would bring titles back.
		var dropped = forwards.Drop();
		await api.ResetDatabase();
		var text = "Every title deleted, with its duplicates, verdicts, merges, notifications and jobs";
		if (dropped > 0) text += $"; {dropped} queued forward(s) dropped";
		await context.Bot.SendMessage(context.ChatId, text, cancellationToken: ct);
	}
}
