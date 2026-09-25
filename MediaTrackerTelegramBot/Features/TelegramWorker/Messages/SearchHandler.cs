using MediaTrackerContracts;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class SearchHandler(ICoreApi api, TitleMessageSender titleMessages) : CommandHandler("/search")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var query = context.Message.Text![7..].Trim();

		// too short to be worth a round trip, and silently so
		if (query.Length < 3) return;

		var titles = await api.GetTitles(query: query);

		foreach (var title in titles)
		{
			await titleMessages.SendAsync(context.Bot, context.ChatId, title, ct);
		}

		if (titles.Count == 0)
		{
			await context.Bot.SendMessage(context.ChatId, "No titles found", cancellationToken: ct);
		}
	}
}
