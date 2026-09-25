using MediaTrackerTelegramBot.DB;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// Drops callback payloads past their expiry. Every listed title writes one, and nothing
/// else ever removes them.
/// </summary>
public sealed class CallbackDataCacheSweeper(
	IServiceScopeFactory scopeFactory,
	ILogger<CallbackDataCacheSweeper> logger) : BackgroundService
{
	private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

	public static Task<int> SweepAsync(BotContext dbContext, CancellationToken ct) =>
		dbContext.CallbackDataCache
			.Where(entry => entry.ExpiresAt < DateTime.UtcNow)
			.ExecuteDeleteAsync(ct);

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		using var timer = new PeriodicTimer(Interval);

		do
		{
			await SweepOnceAsync(stoppingToken);
		}
		while (await SafeWaitAsync(timer, stoppingToken));
	}

	private async Task SweepOnceAsync(CancellationToken ct)
	{
		try
		{
			await using var scope = scopeFactory.CreateAsyncScope();
			var removed = await SweepAsync(scope.ServiceProvider.GetRequiredService<BotContext>(), ct);

			if (removed > 0) logger.LogInformation("swept {Removed} expired callback payloads", removed);
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
			// a failed sweep is not worth stopping the bot for; the next one will try again
			logger.LogError(e, "failed to sweep expired callback payloads");
		}
	}

	private static async Task<bool> SafeWaitAsync(PeriodicTimer timer, CancellationToken ct)
	{
		try
		{
			return await timer.WaitForNextTickAsync(ct);
		}
		catch (OperationCanceledException)
		{
			return false;
		}
	}
}
