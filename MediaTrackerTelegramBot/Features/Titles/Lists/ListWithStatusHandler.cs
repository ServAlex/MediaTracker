using MediaTrackerContracts;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Commands;
using MediaTrackerContracts.Titles;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

public sealed class ListWithStatusHandler(ICoreApi api, Keyboards keyboards)
	: CommandHandler("/listWithStatus", "List titles by status")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var statusCounts = (await api.GetTitleStatusCounts()).ToDictionary(c => c.Status, c => c.Count);

		await context.Bot.SendMessage(
			context.ChatId,
			"Pick status of titles to list:",
			replyMarkup: await keyboards.ColumnAsync(Enum.GetValues<TitleStatus>().Select(status => (
				$"{Enum.GetName(status) ?? "noname"} ({statusCounts.GetValueOrDefault(status, 0)})",
				(ReplyData)new ListTitlesWithStatusData(status)))),
			cancellationToken: ct);
	}
}
