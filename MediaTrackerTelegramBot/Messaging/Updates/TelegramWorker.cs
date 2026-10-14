using MediaTrackerTelegramBot.Infrastructure.Capture;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using MediaTrackerTelegramBot.Features.Releases;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Messaging.Updates;

public sealed class TelegramWorker(
	TelegramBotClient bot,
	IServiceScopeFactory scopeFactory,
	UpdateTelemetry telemetry,
	ILogger<TelegramWorker> logger,
	ForwardQueue forwardQueue,
	UpdateCaptureCoordinator? capture = null) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		await PublishCommandMenuAsync(stoppingToken);

		var lanes = new UpdateLanes(HandleUpdateAsync, HandleErrorAsync, logger, forwardQueue);
		var forwards = lanes.RunForwardsAsync(stoppingToken);

		await bot.ReceiveAsync(lanes.DispatchAsync, HandleErrorAsync, cancellationToken: stoppingToken);
		await forwards;
	}

	// A stale menu is no reason to stay down: /start publishes it again.
	private async Task PublishCommandMenuAsync(CancellationToken ct)
	{
		try
		{
			await using var scope = scopeFactory.CreateAsyncScope();
			await scope.ServiceProvider.GetRequiredService<CommandMenu>().PublishAsync(bot, ct);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			logger.LogWarning(exception, "Could not publish the command menu");
		}
	}

	private Task HandleUpdateAsync(ITelegramBotClient client, Update update, TimeSpan queued, CancellationToken ct) =>
		telemetry.TrackAsync(
			update,
			() => capture is null
				? HandleInScopeAsync(client, update, ct)
				: capture.CaptureAsync(client, update, ct, HandleInScopeAsync),
			queued);

	// One scope per update: the handler and its BotContext live exactly as long as the
	// update being handled.
	private async Task HandleInScopeAsync(ITelegramBotClient client, Update update, CancellationToken ct)
	{
		await using var scope = scopeFactory.CreateAsyncScope();
		await scope.ServiceProvider
			.GetRequiredService<TelegramWorkerUpdateHandler>()
			.HandleUpdateAsync(client, update, ct);
	}

	private async Task HandleErrorAsync(ITelegramBotClient client, Exception exception, CancellationToken ct)
	{
		await using var scope = scopeFactory.CreateAsyncScope();
		await scope.ServiceProvider
			.GetRequiredService<TelegramWorkerUpdateHandler>()
			.HandleErrorAsync(client, exception, ct);
	}
}
