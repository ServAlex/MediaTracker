using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>What /duplicates sends, from a button.</summary>
public sealed class DuplicateReviewStartHandler(DuplicateReviewPresenter presenter) : CallbackHandler<DuplicateReviewStartData>
{
	protected override async Task HandleAsync(DuplicateReviewStartData data, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(0, ReviewScope.All);

		await context.Bot.SendMessage(context.ChatId, text, parseMode: ParseMode.Html, replyMarkup: keyboard, cancellationToken: ct);
	}
}
