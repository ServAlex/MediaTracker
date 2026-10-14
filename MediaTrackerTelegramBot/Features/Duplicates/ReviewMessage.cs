using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Duplicates;

/// <summary>Rewrites a review message with whatever now sits at its position.</summary>
public static class ReviewMessage
{
	/// <summary>The note when the pair or verdict a button acted on was already gone.</summary>
	public const string ResolvedElsewhere = "<i>Already resolved elsewhere; nothing changed.</i>";

	/// <param name="note">An HTML line above it saying what was just done, since the pair it was done to is gone.</param>
	public static async Task ShowAsync(
		DuplicateReviewPresenter presenter, int at, ReviewScope scope, CallbackContext context, CancellationToken ct,
		string? note = null)
	{
		var (text, keyboard) = await presenter.RenderAsync(at, scope);
		await EditAsync(text, keyboard, context, ct, note);
	}

	public static Task EditAsync(
		string text, InlineKeyboardMarkup? keyboard, CallbackContext context, CancellationToken ct, string? note = null) =>
		context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			note is null ? text : $"{note}\n\n{text}",
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
}
