using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MediaTrackerTelegramBot.Infrastructure.Capture;

public sealed class CaptureWriter(IOptions<CaptureOptions> options, ILogger<CaptureWriter> logger)
{
	private static readonly JsonSerializerOptions FileFormat = new() { WriteIndented = true };

	private int _sequence;

	public async Task WriteAsync(CaptureSession session, string label)
	{
		var directory = options.Value.OutputDirectory;
		Directory.CreateDirectory(directory);

		var envelope = new JsonObject
		{
			["capturedAt"] = session.CapturedAt.ToString("O"),
			["update"] = session.Update,
			["botDbBefore"] = session.BotDbBefore,
			["parserCalls"] = new JsonArray([.. session.ParserCalls]),
			["coreCalls"] = new JsonArray([.. session.CoreCalls]),
			["outboundTelegram"] = new JsonArray([.. session.OutboundTelegram]),
			["botDbAfter"] = session.BotDbAfter,
			["exception"] = session.Exception
		};

		var n = Interlocked.Increment(ref _sequence);
		var path = Path.Combine(directory, $"{session.CapturedAt:yyyyMMdd-HHmmss}-{n:D3}-{label}.json");

		await File.WriteAllTextAsync(path, envelope.ToJsonString(FileFormat));
		logger.LogInformation("capture written: {Path}", path);
	}
}
