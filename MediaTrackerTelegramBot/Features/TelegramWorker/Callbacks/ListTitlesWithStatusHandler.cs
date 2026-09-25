using MediaTrackerContracts;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class ListTitlesWithStatusHandler(ICoreApi api, TitleMessageSender titleMessages)
	: CallbackHandler<ListTitlesWithStatusData>
{
	protected override async Task HandleAsync(
		ListTitlesWithStatusData data, CallbackContext context, CancellationToken ct)
	{
		var titles = await api.GetTitles(status: data.S);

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
