using System.Text.Json.Nodes;

namespace MediaTrackerTelegramBot.Infrastructure.Capture;

/// <summary>
/// One handled update together with every answer its handling depended on. Replaying the
/// recorded answers must reproduce the recorded outbound calls — that is what makes a
/// captured session a test case.
/// </summary>
public sealed class CaptureSession
{
	private static readonly AsyncLocal<CaptureSession?> Session = new();

	private readonly Lock _gate = new();

	public static CaptureSession? Current
	{
		get => Session.Value;
		set => Session.Value = value;
	}

	public DateTimeOffset CapturedAt { get; } = DateTimeOffset.UtcNow;
	public JsonNode? Update { get; init; }
	public JsonNode? BotDbBefore { get; init; }
	public JsonNode? BotDbAfter { get; set; }
	public string? Exception { get; set; }

	public List<JsonNode> ParserCalls { get; } = [];
	public List<JsonNode> CoreCalls { get; } = [];
	public List<JsonNode> OutboundTelegram { get; } = [];

	// Markup generation fans out over Task.WhenAll, so appends are not serialised by the caller.
	public void AddParserCall(JsonNode call) => Add(ParserCalls, call);
	public void AddCoreCall(JsonNode call) => Add(CoreCalls, call);
	public void AddOutbound(JsonNode call) => Add(OutboundTelegram, call);

	private void Add(List<JsonNode> target, JsonNode call)
	{
		lock (_gate) target.Add(call);
	}
}
