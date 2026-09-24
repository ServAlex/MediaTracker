using MediaTrackerTelegramBot.Infrastructure.Capture;
using Microsoft.Extensions.Hosting;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public sealed class TelegramWorker(
	TelegramBotClient bot,
	TelegramWorkerUpdateHandler updateHandler,
	UpdateCaptureCoordinator? capture = null) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		Func<ITelegramBotClient, Update, CancellationToken, Task> handleUpdate =
			capture is null
				? updateHandler.HandleUpdateAsync
				: (client, update, ct) => capture.CaptureAsync(client, update, ct, updateHandler.HandleUpdateAsync);

		await bot.ReceiveAsync(
			handleUpdate,
			updateHandler.HandleErrorAsync,
			cancellationToken: stoppingToken);
	}
}
