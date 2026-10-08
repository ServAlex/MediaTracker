using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>Takes the merge buttons away, so none can be pressed by mistake later.</summary>
public sealed class TitleMergeCancelHandler(ReplyMarkupFactory markup) : CallbackHandler<TitleMergeCancelData>
{
	protected override async Task HandleAsync(TitleMergeCancelData data, CallbackContext context, CancellationToken ct) =>
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			"Merge canceled",
			replyMarkup: await markup.MergeCanceledAsync(data.FirstId, data.SecondId),
			cancellationToken: ct);
}
