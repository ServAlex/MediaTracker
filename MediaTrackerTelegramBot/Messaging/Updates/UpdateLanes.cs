using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using MediaTrackerTelegramBot.Features.Releases;

namespace MediaTrackerTelegramBot.Messaging.Updates;

/// <summary>
/// Hands each update to the handler as it arrives — except forwarded releases, which wait in a
/// queue of their own and are handled one at a time.
/// </summary>
/// <remarks>
/// <para>
/// A forward spends seconds waiting on the AI rate limit (3 s apart at 20 requests a minute).
/// Handled inline, twenty forwarded together held up every button pressed behind them for a minute.
/// </para>
/// <para>
/// One at a time, not in parallel: two forwards of one show handled together would both find no
/// existing title and create two, and the rate limit would serialise them anyway. Their order
/// does not matter.
/// </para>
/// </remarks>
public sealed class UpdateLanes(
	Func<ITelegramBotClient, Update, TimeSpan, CancellationToken, Task> handle,
	Func<ITelegramBotClient, Exception, CancellationToken, Task> reportError,
	ILogger logger,
	ForwardQueue? queue = null)
{
	private readonly ForwardQueue _queue = queue ?? new ForwardQueue();

	/// <summary>For the update loop: queues a forward, handles anything else now.</summary>
	public async Task DispatchAsync(ITelegramBotClient client, Update update, CancellationToken ct)
	{
		if (!TelegramWorkerUpdateHandler.IsForwardedRelease(update))
		{
			await handle(client, update, TimeSpan.Zero, ct);
			return;
		}

		await _queue.Writer.WriteAsync((client, update, Stopwatch.GetTimestamp()), ct);
	}

	/// <summary>
	/// Handles queued forwards until stopped. A forward that fails is reported as any failed update
	/// is, and the next one runs.
	/// </summary>
	public async Task RunForwardsAsync(CancellationToken ct)
	{
		try
		{
			await foreach (var (client, update, queued) in _queue.Reader.ReadAllAsync(ct))
			{
				_queue.Started();
				var succeeded = false;
				try
				{
					await handle(client, update, Stopwatch.GetElapsedTime(queued), ct);
					succeeded = true;
				}
				catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
				{
					await reportError(client, e, ct);
				}
				finally
				{
					_queue.Finished(succeeded);
				}
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			// Telegram considers these delivered and will not send them again.
			if (_queue.Reader.Count > 0)
				logger.LogWarning("Stopping with {Count} forwarded release(s) still queued; forward them again.", _queue.Reader.Count);
		}
	}
}
