using System.Text.Json;
using System.Text.Json.Nodes;
using MediaTracker.Ai.ReleaseParsing;
using MediaTrackerContracts;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Entities;
using MediaTrackerTelegramBot.Features.TelegramWorker;
using MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;
using MediaTrackerTelegramBot.Features.TelegramWorker.Forwarded;
using MediaTrackerTelegramBot.Features.TelegramWorker.Messages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Tests.Replay;

public sealed record ReplayResult(
	List<JsonObject> Outbound,
	List<JsonObject> CoreCalls,
	List<string> ParserCalls,
	BotDbSnapshot BotDbAfter,
	string? Exception);

/// <summary>
/// Runs one captured session against the real handler, with Core, the model and Telegram
/// replaced by their recordings. What comes back is the whole observable behaviour.
/// </summary>
public static class ReplayHost
{
	/// <summary>The id tools/scrub_captures.py maps the real sender to.</summary>
	private const long TestUserId = 100000001;


	public static async Task<ReplayResult> ReplayAsync(CapturedSession session, string connectionString)
	{
		var core = new RecordedCoreHandler(session.CoreCalls);
		var parser = new RecordedReleaseParser(session.ParserCalls);
		var bot = new RecordingBotClient();

		var services = new ServiceCollection();
		services.AddLogging();
		services.AddSingleton(new UserWhitelist([TestUserId]));
		services.AddSingleton<IReleaseParser>(parser);
		services.AddScoped<TelegramWorkerUpdateHandler>();
		services.AddScoped<ReplyMarkupFactory>();
		services.AddScoped<TitleMessageSender>();
		services.AddScoped<TitleListPresenter>();
		services.AddScoped<DuplicateReviewPresenter>();
		services.AddScoped<VerdictReviewPresenter>();
		services.AddScoped<CallbackDispatcher>();
		services.AddScoped<MessageDispatcher>();
		services.AddScoped<ForwardedReleaseHandler>();
		Register<ICallbackHandler>(services);
		Register<IMessageHandler>(services);
		services.AddDbContext<BotContext>(o => o.UseNpgsql(connectionString));
		services
			.AddRefitGeneratedClient<ICoreApi>()
			.ConfigureHttpClient(c => c.BaseAddress = new Uri("http://core:8080"))
			.ConfigurePrimaryHttpMessageHandler(() => core);

		await using var provider = services.BuildServiceProvider();

		await SeedAsync(provider, session.BotDbBefore);

		var update = JsonSerializer.Deserialize<Update>(session.Update.GetRawText(), JsonBotAPI.Options)!;

		string? exception = null;
		try
		{
			// one scope per update, as TelegramWorker does
			await using var scope = provider.CreateAsyncScope();
			await scope.ServiceProvider
				.GetRequiredService<TelegramWorkerUpdateHandler>()
				.HandleUpdateAsync(bot, update, CancellationToken.None);
		}
		catch (Exception e)
		{
			exception = $"{e.GetType().FullName}: {e.Message}";
		}

		return new ReplayResult(bot.Sent, core.Calls, parser.Calls, await ReadBackAsync(provider), exception);
	}

	// mirrors AddTelegramWorkerFeature: handlers are found, not listed
	private static void Register<TService>(IServiceCollection services)
	{
		foreach (var implementation in typeof(TService).Assembly.GetTypes()
			.Where(t => t is { IsAbstract: false, IsInterface: false } && t.IsAssignableTo(typeof(TService))))
		{
			services.AddScoped(typeof(TService), implementation);
		}
	}

	private static async Task SeedAsync(IServiceProvider provider, BotDbSnapshot snapshot)
	{
		using var scope = provider.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<BotContext>();

		await db.Database.ExecuteSqlRawAsync(
			"""TRUNCATE "ChatConfigs", "CallbackDataCache";""");

		db.ChatConfigs.AddRange(snapshot.ChatConfigs.Select(c => new ChatConfig
		{
			ChatId = c.ChatId,
			Role = c.Role,
			ChatName = c.ChatName
		}));

		db.CallbackDataCache.AddRange(snapshot.CallbackDataCache.Select(c => new CallbackDataCache
		{
			Id = c.Id,
			Payload = c.Payload,
			// Npgsql rejects a non-UTC DateTime for timestamptz, and the JSON round-trip loses the kind.
			ExpiresAt = DateTime.SpecifyKind(c.ExpiresAt, DateTimeKind.Utc)
		}));

		await db.SaveChangesAsync();
	}

	private static async Task<BotDbSnapshot> ReadBackAsync(IServiceProvider provider)
	{
		using var scope = provider.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<BotContext>();

		return new BotDbSnapshot
		{
			ChatConfigs = await db.ChatConfigs.AsNoTracking().OrderBy(c => c.ChatId)
				.Select(c => new CapturedChatConfig { ChatId = c.ChatId, Role = c.Role, ChatName = c.ChatName })
				.ToListAsync(),
			CallbackDataCache = await db.CallbackDataCache.AsNoTracking().OrderBy(c => c.Id)
				.Select(c => new CapturedCallbackData { Id = c.Id, Payload = c.Payload, ExpiresAt = c.ExpiresAt })
				.ToListAsync()
		};
	}
}
