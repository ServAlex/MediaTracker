using MediaTrackerContracts;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class ListWithStatusHandler(ICoreApi api, ReplyMarkupFactory markup)
	: CommandHandler("/listWithStatus", "List titles by status")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var statusCounts = (await api.GetTitleStatusCounts()).ToDictionary(c => c.Status, c => c.Count);

		await context.Bot.SendMessage(
			context.ChatId,
			"Pick status of titles to list:",
			replyMarkup: await markup.ListWithStatusAsync(statusCounts),
			cancellationToken: ct);
	}
}
