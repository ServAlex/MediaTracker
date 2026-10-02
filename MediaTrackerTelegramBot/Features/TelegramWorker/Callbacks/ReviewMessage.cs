using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>Rewrites a review message with whatever now sits at its position.</summary>
public static class ReviewMessage
{
	public static async Task ShowAsync(
		DuplicateReviewPresenter presenter, int at, ReviewScope scope, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(at, scope);
		await EditAsync(text, keyboard, context, ct);
	}

	public static Task EditAsync(string text, InlineKeyboardMarkup? keyboard, CallbackContext context, CancellationToken ct) =>
		context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
}
