using MediaTrackerTelegramBot.Infrastructure.Capture;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public sealed class TelegramWorker(
	TelegramBotClient bot,
	IServiceScopeFactory scopeFactory,
	UpdateTelemetry telemetry,
	UpdateCaptureCoordinator? capture = null) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		Func<ITelegramBotClient, Update, CancellationToken, Task> handleUpdate = HandleUpdateAsync;

		await bot.ReceiveAsync(
			capture is null
				? handleUpdate
				: (client, update, ct) => capture.CaptureAsync(client, update, ct, handleUpdate),
			HandleErrorAsync,
			cancellationToken: stoppingToken);
	}

	// One scope per update: the handler and its BotContext live exactly as long as the
	// update being handled.
	private Task HandleUpdateAsync(ITelegramBotClient client, Update update, CancellationToken ct) =>
		telemetry.TrackAsync(update, async () =>
		{
			await using var scope = scopeFactory.CreateAsyncScope();
			await scope.ServiceProvider
				.GetRequiredService<TelegramWorkerUpdateHandler>()
				.HandleUpdateAsync(client, update, ct);
		});

	private async Task HandleErrorAsync(ITelegramBotClient client, Exception exception, CancellationToken ct)
	{
		await using var scope = scopeFactory.CreateAsyncScope();
		await scope.ServiceProvider
			.GetRequiredService<TelegramWorkerUpdateHandler>()
			.HandleErrorAsync(client, exception, ct);
	}
}
