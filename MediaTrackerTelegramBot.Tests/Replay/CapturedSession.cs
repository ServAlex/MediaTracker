using System.Text.Json;
using System.Text.Json.Serialization;
using MediaTrackerTelegramBot.DB.Enums;

namespace MediaTrackerTelegramBot.Tests.Replay;

/// <summary>
/// A session recorded from the running bot: one update, every answer its handling depended
/// on, and what it did in response.
/// </summary>
public sealed class CapturedSession
{
	public static readonly JsonSerializerOptions ReadOptions = new()
	{
		PropertyNameCaseInsensitive = true,
		Converters = { new JsonStringEnumConverter() }
	};

	public JsonElement Update { get; init; }
	public BotDbSnapshot BotDbBefore { get; init; } = new();
	public List<CapturedParserCall> ParserCalls { get; init; } = [];
	public List<CapturedCoreCall> CoreCalls { get; init; } = [];
	public List<CapturedOutboundCall> OutboundTelegram { get; init; } = [];
	public string? Exception { get; init; }

	public static CapturedSession Load(string path) =>
		JsonSerializer.Deserialize<CapturedSession>(File.ReadAllText(path), ReadOptions)
		?? throw new InvalidOperationException($"empty capture: {path}");
}

public sealed class BotDbSnapshot
{
	public List<CapturedChatConfig> ChatConfigs { get; init; } = [];
	public List<CapturedCallbackData> CallbackDataCache { get; init; } = [];
}

public sealed class CapturedChatConfig
{
	public long ChatId { get; init; }
	public ChatRole Role { get; init; }
	public string ChatName { get; init; } = "";
}

public sealed class CapturedCallbackData
{
	public Guid Id { get; init; }
	public string Payload { get; init; } = "";
	public DateTime ExpiresAt { get; init; }
}

public sealed class CapturedParserCall
{
	public string ChannelName { get; init; } = "";
	public string Text { get; init; } = "";
	public JsonElement? Result { get; init; }
}

public sealed class CapturedCoreCall
{
	public string Method { get; init; } = "";
	public string Path { get; init; } = "";
	public int StatusCode { get; init; }
	public JsonElement? ResponseBody { get; init; }

	public string Key => $"{Method} {Path}";
}

public sealed class CapturedOutboundCall
{
	public string Method { get; init; } = "";
	public JsonElement Payload { get; init; }
}
