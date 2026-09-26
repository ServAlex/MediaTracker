using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleListPageHandler(TitleListPresenter presenter) : CallbackHandler<TitleListPageData>
{
	protected override async Task HandleAsync(TitleListPageData data, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(data.Query, data.Status, data.Page);

		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
	}
}
