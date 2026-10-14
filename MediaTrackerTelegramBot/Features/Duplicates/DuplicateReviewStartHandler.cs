using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Duplicates;

/// <summary>What /duplicates sends, from a button: a new message, so what it was pressed on stays.</summary>
public sealed class DuplicateReviewStartHandler(DuplicateReviewPresenter presenter) : CallbackHandler<DuplicateReviewStartData>
{
	protected override async Task HandleAsync(DuplicateReviewStartData data, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(0, data.Scope);

		await context.Bot.SendMessage(context.ChatId, text, parseMode: ParseMode.Html, replyMarkup: keyboard, cancellationToken: ct);
	}
}
