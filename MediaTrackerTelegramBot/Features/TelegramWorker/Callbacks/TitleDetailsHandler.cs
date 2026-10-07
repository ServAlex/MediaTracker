using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleDetailsHandler(ICoreApi api, ReplyMarkupFactory markup) : CallbackHandler<TitleDetailsData>
{
	protected override async Task HandleAsync(TitleDetailsData data, CallbackContext context, CancellationToken ct)
	{
		var (_, text, menu, preview) = await TitleDetailsView.LoadAsync(api, markup, data.Id);

		await context.Bot.SendMessage(
			context.ChatId,
			text,
			parseMode: ParseMode.Html,
			linkPreviewOptions: preview,
			replyMarkup: menu,
			cancellationToken: ct);
	}
}
