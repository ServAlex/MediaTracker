using MediaTrackerTelegramBot.DB;
using Microsoft.Extensions.Logging;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>
/// Decodes callback_data and hands it to the handler registered for its type.
/// </summary>
public sealed class CallbackDispatcher
{
	private readonly BotContext dbContext;
	private readonly ILogger<CallbackDispatcher> logger;
	private readonly Dictionary<Type, ICallbackHandler> handlers;

	public CallbackDispatcher(
		BotContext dbContext,
		ILogger<CallbackDispatcher> logger,
		IEnumerable<ICallbackHandler> handlers)
	{
		this.dbContext = dbContext;
		this.logger = logger;
		this.handlers = handlers.ToDictionary(h => h.DataType);
	}

	public async Task DispatchAsync(CallbackContext context, string data, CancellationToken ct)
	{
		try
		{
			await RunAsync(context, data, ct);
		}
		finally
		{
			// Telegram spins the button until the query is answered, so a handler that threw
			// must not skip it.
			await AnswerAsync(context, ct);
		}
	}

	private async Task AnswerAsync(CallbackContext context, CancellationToken ct)
	{
		try
		{
			await context.Bot.AnswerCallbackQuery(context.CallbackQueryId, cancellationToken: ct);
		}
		catch (Exception e)
		{
			// swallowed: throwing here would replace whatever the handler was failing with
			logger.LogError(e, "failed to answer callback query");
		}
	}

	private async Task RunAsync(CallbackContext context, string data, CancellationToken ct)
	{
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
	}
}
