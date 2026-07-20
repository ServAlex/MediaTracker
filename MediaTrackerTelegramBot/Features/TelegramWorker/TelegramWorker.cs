using Microsoft.Extensions.Hosting;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public sealed class TelegramWorker(TelegramBotClient bot, TelegramWorkerUpdateHandler updateHandler) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		await bot.ReceiveAsync(
			updateHandler.HandleUpdateAsync,
			updateHandler.HandleErrorAsync,
			cancellationToken: stoppingToken);
	}
}