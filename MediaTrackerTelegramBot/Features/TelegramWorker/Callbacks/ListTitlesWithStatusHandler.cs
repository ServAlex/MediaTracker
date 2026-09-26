using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class ListTitlesWithStatusHandler(TitleListPresenter presenter)
	: CallbackHandler<ListTitlesWithStatusData>
{
	protected override async Task HandleAsync(
		ListTitlesWithStatusData data, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(query: null, status: data.S, page: 0);

		await context.Bot.SendMessage(
			context.ChatId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
	}
}
