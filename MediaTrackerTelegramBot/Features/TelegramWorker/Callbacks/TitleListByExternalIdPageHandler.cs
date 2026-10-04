using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleListByExternalIdPageHandler(TitleListPresenter presenter)
	: CallbackHandler<TitleListByExternalIdPageData>
{
	protected override async Task HandleAsync(
		TitleListByExternalIdPageData data, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(query: null, status: null, data.Page, data.State);

		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
	}
}
