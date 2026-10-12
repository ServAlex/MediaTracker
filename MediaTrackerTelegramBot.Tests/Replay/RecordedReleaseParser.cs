using System.Text.Json;
using MediaTracker.Ai.ReleaseParsing;

namespace MediaTrackerTelegramBot.Tests.Replay;

/// <summary>Replays what the model answered, so the test is deterministic and free.</summary>
public sealed class RecordedReleaseParser(IEnumerable<CapturedParserCall> recorded) : IReleaseParser
{
	private readonly Queue<CapturedParserCall> _calls = new(recorded);

	public List<string> Calls { get; } = [];

	public Task<ParsedRelease?> ParseAsync(string channelName, string text, CancellationToken cancellationToken = default)
	{
		Calls.Add(channelName);

		if (_calls.Count == 0)
			throw new InvalidOperationException($"unrecorded parser call for channel {channelName}");

		var recordedCall = _calls.Dequeue();
		var result = recordedCall.Result is { } json
			? JsonSerializer.Deserialize<ParsedRelease>(json.GetRawText(), CapturedSession.ReadOptions)
			: null;

		return Task.FromResult(result);
	}
}
