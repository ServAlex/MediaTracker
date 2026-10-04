using System.Diagnostics;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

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
	ILogger logger)
{
	// Read by one loop, but not created as single-reader: that variant cannot count what is left,
	// which the shutdown warning needs.
	private readonly Channel<(ITelegramBotClient Client, Update Update, long Queued)> forwards =
		Channel.CreateUnbounded<(ITelegramBotClient, Update, long)>();

	/// <summary>For the update loop: queues a forward, handles anything else now.</summary>
	public Task DispatchAsync(ITelegramBotClient client, Update update, CancellationToken ct) =>
		TelegramWorkerUpdateHandler.IsForwardedRelease(update)
			? forwards.Writer.WriteAsync((client, update, Stopwatch.GetTimestamp()), ct).AsTask()
			: handle(client, update, TimeSpan.Zero, ct);

	/// <summary>
	/// Handles queued forwards until stopped. A forward that fails is reported as any failed update
	/// is, and the next one runs.
	/// </summary>
	public async Task RunForwardsAsync(CancellationToken ct)
	{
		try
		{
			await foreach (var (client, update, queued) in forwards.Reader.ReadAllAsync(ct))
			{
				try
				{
					await handle(client, update, Stopwatch.GetElapsedTime(queued), ct);
				}
				catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
				{
					await reportError(client, e, ct);
				}
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			// Telegram considers these delivered and will not send them again.
			if (forwards.Reader.Count > 0)
				logger.LogWarning("Stopping with {Count} forwarded release(s) still queued; forward them again.", forwards.Reader.Count);
		}
	}
}
