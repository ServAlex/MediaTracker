using MediaTrackerTelegramBot.DB;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Messaging.Callbacks;

/// <summary>
/// Decodes callback_data and hands it to the handler registered for its type.
/// </summary>
public sealed class CallbackDispatcher
{
	private readonly BotContext _dbContext;
	private readonly ILogger<CallbackDispatcher> _logger;
	private readonly Dictionary<Type, ICallbackHandler> _handlers;

	public CallbackDispatcher(
		BotContext dbContext,
		ILogger<CallbackDispatcher> logger,
		IEnumerable<ICallbackHandler> handlers)
	{
		_dbContext = dbContext;
		_logger = logger;
		_handlers = handlers.ToDictionary(h => h.DataType);
	}

	public async Task DispatchAsync(CallbackContext context, string data, CancellationToken ct)
	{
		try
		{
			await RunAsync(context, data, ct);
		}
		catch
		{
			// Telegram spins the button until the query is answered, so a handler that threw
			// must not skip it, and the answer is where the user learns it failed.
			await AnswerAsync(context, ct, "Something went wrong; nothing may have changed");
			throw;
		}

		await AnswerAsync(context, ct, null);
	}

	/// <param name="failure">Shown to the user as an alert; null for a silent answer.</param>
	private async Task AnswerAsync(CallbackContext context, CancellationToken ct, string? failure)
	{
		try
		{
			await context.Bot.AnswerCallbackQuery(context.CallbackQueryId, failure, showAlert: failure is not null, cancellationToken: ct);
		}
		catch (Exception e)
		{
			// swallowed: throwing here would replace whatever the handler was failing with
			_logger.LogError(e, "failed to answer callback query");
		}
	}

	private async Task RunAsync(CallbackContext context, string data, CancellationToken ct)
	{
		var decoded = await ReplyDataCodec.DecodeAsync(data, _dbContext);

		if (decoded is null)
		{
			await context.Bot.SendMessage(context.ChatId, "button expired, regenerate", cancellationToken: ct);
		}
		else if (_handlers.TryGetValue(decoded.GetType(), out var handler))
		{
			await handler.HandleAsync(decoded, context, ct);
		}
		else
		{
			throw new NotSupportedException($"Unhandled reply type: {decoded.GetType()}");
		}
	}
}
