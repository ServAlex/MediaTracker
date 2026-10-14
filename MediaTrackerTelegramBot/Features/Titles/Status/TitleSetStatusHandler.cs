using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Titles.Status;

public sealed class TitleSetStatusHandler(ICoreApi api, Keyboards keyboards, TitleDetailsInList details)
	: CallbackHandler<TitleSetStatusData>
{
	protected override async Task HandleAsync(TitleSetStatusData data, CallbackContext context, CancellationToken ct)
	{
		// Read before writing: this is where the status it is moving from comes from, and it
		// is true at the moment of the press rather than when the button was drawn.
		var title = await api.GetTitle(data.Id);
		await api.SetTitleStatus(data.Id, new SetTitleStatusDto(data.S));

		// In a list by status the title leaves it, and the details move on to the next.
		var move = $"{title.Status} -> <b>{data.S}</b>";
		var record = $"<b>{Escape(title.DisplayName)}</b>\n{move}";
		var redrawn = data.Origin is { } origin
			&& await details.TryRedrawAsync(
				context.Bot, context.ChatId, origin, title.Id, new ChangeNote($"<i>{Escape(title.DisplayName)}\n{move}</i>", $"<i>{move}</i>"), ct);

		// The menu has done its job; it becomes the record of the move, without buttons that
		// would set a status the message no longer describes — only the way to the title, unless
		// the details it was opened from show it already.
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			record,
			parseMode: ParseMode.Html,
			replyMarkup: redrawn ? null : await keyboards.RowAsync(TitleDetailsButtons.Row(title.Id)),
			cancellationToken: ct);
	}
}
