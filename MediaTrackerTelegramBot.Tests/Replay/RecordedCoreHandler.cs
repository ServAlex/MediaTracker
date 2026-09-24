using System.Net;
using System.Text;
using System.Text.Json;

namespace MediaTrackerTelegramBot.Tests.Replay;

/// <summary>
/// Serves Core's recorded answers. Sits under the real Refit client rather than replacing
/// ICoreApi, so the DTO contract and Refit's own serialisation stay in the test.
/// </summary>
public sealed class RecordedCoreHandler(IEnumerable<CapturedCoreCall> recorded) : HttpMessageHandler
{
	private readonly Dictionary<string, Queue<CapturedCoreCall>> byKey = recorded
		.GroupBy(c => c.Key)
		.ToDictionary(g => g.Key, g => new Queue<CapturedCoreCall>(g));

	public List<string> Calls { get; } = [];

	protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var key = $"{request.Method.Method} {request.RequestUri!.PathAndQuery}";
		Calls.Add(key);

		if (!byKey.TryGetValue(key, out var queue) || queue.Count == 0)
			throw new InvalidOperationException(
				$"unrecorded Core call: {key}. Recorded: {string.Join(", ", byKey.Keys)}");

		var recordedCall = queue.Dequeue();
		var body = recordedCall.ResponseBody;

		// Core's plain-text endpoints were recorded as a JSON string, so a string here means
		// text; handing back its raw form would give Refit a quoted copy.
		var (content, mediaType) = body?.ValueKind == JsonValueKind.String
			? (body.Value.GetString() ?? "", "text/plain")
			: (body?.GetRawText() ?? "", "application/json");

		return Task.FromResult(new HttpResponseMessage((HttpStatusCode)recordedCall.StatusCode)
		{
			Content = new StringContent(content, Encoding.UTF8, mediaType)
		});
	}
}
