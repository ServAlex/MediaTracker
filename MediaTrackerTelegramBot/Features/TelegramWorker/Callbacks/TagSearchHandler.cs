using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>A new message, unlike paging: the relations message it is pressed under stays.</summary>
public sealed class TagSearchHandler(TitleListPresenter presenter) : CallbackHandler<TagSearchData>
{
	protected override async Task HandleAsync(TagSearchData data, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(data.Hashtag, status: null, page: 0);

		await context.Bot.SendMessage(
			context.ChatId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
	}
}
