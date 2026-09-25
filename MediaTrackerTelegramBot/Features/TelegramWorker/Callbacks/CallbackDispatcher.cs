using MediaTrackerTelegramBot.DB;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>
/// Decodes callback_data and hands it to the handler registered for its type.
/// </summary>
public sealed class CallbackDispatcher
{
	private readonly BotContext dbContext;
	private readonly Dictionary<Type, ICallbackHandler> handlers;

	public CallbackDispatcher(BotContext dbContext, IEnumerable<ICallbackHandler> handlers)
	{
		this.dbContext = dbContext;
		this.handlers = handlers.ToDictionary(h => h.DataType);
	}

	public async Task DispatchAsync(CallbackContext context, string data, CancellationToken ct)
	{
		if (data == "Cancel")
		{
			await context.Bot.AnswerCallbackQuery(context.CallbackQueryId, cancellationToken: ct);
			return;
		}

		var decoded = await ReplyDataCodec.DecodeAsync(data, dbContext);

		if (decoded is null)
		{
			await context.Bot.SendMessage(context.ChatId, "button expired, regenerate", cancellationToken: ct);
		}
		else if (handlers.TryGetValue(decoded.GetType(), out var handler))
		{
			await handler.HandleAsync(decoded, context, ct);
		}
		else
		{
			throw new NotSupportedException($"Unhandled reply type: {decoded.GetType()}");
		}

		await context.Bot.AnswerCallbackQuery(context.CallbackQueryId, cancellationToken: ct);
	}
}
