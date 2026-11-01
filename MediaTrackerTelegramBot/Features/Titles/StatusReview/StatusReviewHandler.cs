using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.Titles.StatusReview;

public sealed class StatusReviewHandler(ICoreApi api, Keyboards keyboards)
	: CommandHandler("/statusReview", "Set statuses title by title")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var statusCounts = (await api.GetTitleStatusCounts()).ToDictionary(c => c.Status, c => c.Count);

		await context.Bot.SendMessage(
			context.ChatId,
			"Pick status of titles to review:",
			replyMarkup: await keyboards.ColumnAsync(Enum.GetValues<TitleStatus>().Select(status => (
				$"{Enum.GetName(status) ?? "noname"} ({statusCounts.GetValueOrDefault(status, 0)})",
				(ReplyData)new StatusReviewStartData(status)))),
			cancellationToken: ct);
	}
}
