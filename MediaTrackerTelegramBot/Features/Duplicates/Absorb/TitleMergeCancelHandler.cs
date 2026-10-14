using Microsoft.Extensions.Logging;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Duplicates.Absorb;

/// <summary>Takes the merge buttons away, so none can be pressed by mistake later.</summary>
public sealed class TitleMergeCancelHandler(Keyboards keyboards, ILogger<TitleMergeCancelHandler> logger)
	: CallbackHandler<TitleMergeCancelData>
{
	protected override async Task HandleAsync(TitleMergeCancelData data, CallbackContext context, CancellationToken ct)
	{
		await MessageCleanup.TryDeleteAsync(context.Bot, context.ChatId, data.PromptId, logger, ct);

		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			"Merge canceled",
			replyMarkup: await keyboards.RowAsync(MergeButtons.Details(data.FirstId, data.SecondId)),
			cancellationToken: ct);
	}
}
