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
		await api.SetTitleStatus(data.Id, new SetTitleStatusDto(data.S));

		// The menu has done its job; it becomes the record of the move, without buttons that
		// would set a status the message no longer describes.
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			$"<b>{Escape(data.Name)}</b>\n{data.Was} -> <b>{data.S}</b>",
			parseMode: ParseMode.Html,
			cancellationToken: ct);

		var title = await api.GetTitle(data.Id);
		await titleMessages.SendAsync(context.Bot, context.ChatId, title, ct);
	}
}
