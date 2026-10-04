using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class SearchHandler(TitleListPresenter presenter) : CommandHandler("/search", "Search titles by name", "name")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var query = Arguments(context.Message);

		// too short to be worth a round trip, and silently so
		if (query.Length < 3) return;

		var (text, keyboard) = await presenter.RenderAsync(query, status: null, page: 0);

		await context.Bot.SendMessage(
			context.ChatId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
	}
}
