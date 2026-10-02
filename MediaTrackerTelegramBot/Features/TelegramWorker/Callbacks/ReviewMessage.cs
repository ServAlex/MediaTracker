using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>Rewrites a review message with whatever now sits at its position.</summary>
public static class ReviewMessage
{
	public static async Task ShowAsync(
		DuplicateReviewPresenter presenter, int at, ReviewScope scope, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(at, scope);

		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
	}
}
