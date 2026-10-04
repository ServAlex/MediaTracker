using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleSetStatusShowMenuHandler(ICoreApi api, ReplyMarkupFactory markup)
	: CallbackHandler<TitleSetStatusShowMenuData>
{
	protected override async Task HandleAsync(
		TitleSetStatusShowMenuData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);

		await context.Bot.SendMessage(
			context.ChatId,
			$"Set status for\n<b>{Escape(title.Shown())}</b>",
			parseMode: ParseMode.Html,
			replyMarkup: await markup.SetStatusMenuAsync(data.Id),
			cancellationToken: ct);
	}
}
