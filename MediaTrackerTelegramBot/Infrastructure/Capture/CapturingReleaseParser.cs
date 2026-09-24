using System.Text.Json;
using System.Text.Json.Nodes;
using MediaTracker.Ai.ReleaseParsing;

namespace MediaTrackerTelegramBot.Infrastructure.Capture;

/// <summary>
/// Records what the model answered, so replayed tests are deterministic and cost nothing.
/// </summary>
public sealed class CapturingReleaseParser(IReleaseParser inner) : IReleaseParser
{
	public async Task<ParsedRelease?> ParseAsync(string channelName, string text, CancellationToken cancellationToken = default)
	{
		var result = await inner.ParseAsync(channelName, text, cancellationToken);

		CaptureSession.Current?.AddParserCall(new JsonObject
		{
			["channelName"] = channelName,
			["text"] = text,
			["result"] = result is null ? null : JsonSerializer.SerializeToNode(result)
		});

		return result;
	}
}
