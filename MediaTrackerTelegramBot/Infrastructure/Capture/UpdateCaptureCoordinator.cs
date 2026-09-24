using System.Text.Json;
using System.Text.Json.Nodes;
using MediaTrackerTelegramBot.DB;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Infrastructure.Capture;

/// <summary>
/// Opens a session per update and writes it as one file — one captured file is one
/// replayable test case.
/// </summary>
public sealed class UpdateCaptureCoordinator(
	IServiceProvider services,
	CaptureWriter writer,
	ILogger<UpdateCaptureCoordinator> logger)
{
	public async Task CaptureAsync(
		ITelegramBotClient botClient,
		Update update,
		CancellationToken ct,
		Func<ITelegramBotClient, Update, CancellationToken, Task> handle)
	{
		var session = new CaptureSession
		{
			Update = JsonSerializer.SerializeToNode(update, JsonBotAPI.Options),
			BotDbBefore = await SnapshotDbAsync()
		};

		CaptureSession.Current = session;
		try
		{
			await handle(new CapturingBotClient(botClient), update, ct);
		}
		catch (Exception e)
		{
			// A throwing update is a case worth pinning, so it is recorded, not swallowed.
			session.Exception = $"{e.GetType().FullName}: {e.Message}";
			throw;
		}
		finally
		{
			CaptureSession.Current = null;
			await WriteAsync(session, update.Type.ToString());
		}
	}

	private async Task WriteAsync(CaptureSession session, string label)
	{
		try
		{
			session.BotDbAfter = await SnapshotDbAsync();
			await writer.WriteAsync(session, label);
		}
		catch (Exception e)
		{
			logger.LogError(e, "failed to write capture");
		}
	}

	// The handler reads chat roles and resolves callback references, so replay needs the
	// rows it saw. Taken either side: the difference is what the update wrote.
	private async Task<JsonNode?> SnapshotDbAsync()
	{
		using var scope = services.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<BotContext>();

		return new JsonObject
		{
			["chatConfigs"] = JsonSerializer.SerializeToNode(
				await db.ChatConfigs.AsNoTracking().OrderBy(c => c.ChatId).ToListAsync()),
			["callbackDataCache"] = JsonSerializer.SerializeToNode(
				await db.CallbackDataCache.AsNoTracking().OrderBy(c => c.Id).ToListAsync())
		};
	}
}
