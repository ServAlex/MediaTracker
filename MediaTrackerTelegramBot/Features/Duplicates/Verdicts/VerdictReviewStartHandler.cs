using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Duplicates.Verdicts;

/// <summary>A title's verdicts as a new message, so the details it was pressed on stay.</summary>
public sealed class VerdictReviewStartHandler(VerdictReviewPresenter presenter) : CallbackHandler<VerdictReviewStartData>
{
	protected override async Task HandleAsync(VerdictReviewStartData data, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(0, data.TitleId);

		await context.Bot.SendMessage(context.ChatId, text, parseMode: ParseMode.Html, replyMarkup: keyboard, cancellationToken: ct);
	}
}
