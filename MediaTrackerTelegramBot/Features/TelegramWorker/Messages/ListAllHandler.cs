using MediaTrackerContracts;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class ListAllHandler(ICoreApi api, TitleMessageSender titleMessages) : CommandHandler("/listAll")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var titles = await api.GetTitles();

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
