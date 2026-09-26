using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class ListAllHandler(TitleListPresenter presenter) : CommandHandler("/listAll")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(query: null, status: null, page: 0);

		await context.Bot.SendMessage(
			context.ChatId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
	}
}
