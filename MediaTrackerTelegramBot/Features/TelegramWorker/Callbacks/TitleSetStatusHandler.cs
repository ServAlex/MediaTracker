using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleSetStatusHandler(ICoreApi api, TitleMessageSender titleMessages)
	: CallbackHandler<TitleSetStatusData>
{
	protected override async Task HandleAsync(TitleSetStatusData data, CallbackContext context, CancellationToken ct)
	{
		// Read before writing: this is where the status it is moving from comes from, and it
		// is true at the moment of the press rather than when the button was drawn.
		var title = await api.GetTitle(data.Id);
		await api.SetTitleStatus(data.Id, new SetTitleStatusDto(data.S));

		// The menu has done its job; it becomes the record of the move, without buttons that
		// would set a status the message no longer describes.
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			$"<b>{Escape(title.Shown())}</b>\n{title.Status} -> <b>{data.S}</b>",
			parseMode: ParseMode.Html,
			cancellationToken: ct);

		await titleMessages.SendAsync(context.Bot, context.ChatId, title with { Status = data.S }, ct);
	}
}
