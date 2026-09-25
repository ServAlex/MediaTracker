using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleSetStatusShowMenuHandler(ReplyMarkupFactory markup)
	: CallbackHandler<TitleSetStatusShowMenuData>
{
	protected override async Task HandleAsync(
		TitleSetStatusShowMenuData data, CallbackContext context, CancellationToken ct) =>
		await context.Bot.SendMessage(
			context.ChatId,
			$"Set status for\n{data.Name}",
			replyMarkup: await markup.SetStatusMenuAsync(data.Id, data.Name, data.Status),
			cancellationToken: ct);
}
