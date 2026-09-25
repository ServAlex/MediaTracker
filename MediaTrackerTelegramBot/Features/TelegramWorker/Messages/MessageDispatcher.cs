using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class MessageDispatcher(IEnumerable<IMessageHandler> handlers)
{
	private readonly List<IMessageHandler> ordered = [.. handlers.OrderBy(h => h.Order)];

	/// <summary>First match wins; a message matching nothing is ignored, as before.</summary>
	public async Task DispatchAsync(MessageContext context, CancellationToken ct)
	{
		var handler = ordered.FirstOrDefault(h => h.Matches(context.Message));

		if (handler is not null)
			await handler.HandleAsync(context, ct);
	}
}
