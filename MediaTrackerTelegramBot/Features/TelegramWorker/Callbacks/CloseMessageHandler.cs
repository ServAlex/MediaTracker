using Microsoft.Extensions.Logging;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class CloseMessageHandler(ILogger<CloseMessageHandler> logger) : CallbackHandler<CloseMessageData>
{
	protected override Task HandleAsync(CloseMessageData data, CallbackContext context, CancellationToken ct) =>
		MessageCleanup.TryDeleteAsync(context.Bot, context.ChatId, context.MessageId, logger, ct);
}
