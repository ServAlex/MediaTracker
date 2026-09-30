using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleDetailsHandler(ICoreApi api, ReplyMarkupFactory markup) : CallbackHandler<TitleDetailsData>
{
	protected override async Task HandleAsync(TitleDetailsData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var sources = await api.GetSourcesForTitle(data.Id);

		await context.Bot.SendMessage(
			context.ChatId,
			TitleDetailsText.Render(title, sources),
			parseMode: ParseMode.Html,
			replyMarkup: await markup.TitleDetailsMenuAsync(title, sources),
			cancellationToken: ct);
	}
}
