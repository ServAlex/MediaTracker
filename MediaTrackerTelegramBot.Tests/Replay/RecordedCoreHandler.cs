using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MediaTrackerTelegramBot.Tests.Replay;

/// <summary>
/// Serves Core's recorded answers. Sits under the real Refit client rather than replacing
/// ICoreApi, so the DTO contract and Refit's own serialisation stay in the test.
/// </summary>
public sealed class RecordedCoreHandler(IEnumerable<CapturedCoreCall> recorded) : HttpMessageHandler
{
	private readonly Dictionary<string, Queue<CapturedCoreCall>> _byKey = recorded
		.GroupBy(c => c.Key)
		.ToDictionary(g => g.Key, g => new Queue<CapturedCoreCall>(g));

	public List<JsonObject> Calls { get; } = [];

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var key = $"{request.Method.Method} {request.RequestUri!.PathAndQuery}";

		// the body matters as much as the route: it is the DTO the bot sends Core
		var sent = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
		Calls.Add(new JsonObject
		{
			["call"] = key,
			["body"] = sent is null ? null : JsonNode.Parse(sent)
		});

		if (!_byKey.TryGetValue(key, out var queue) || queue.Count == 0)
			throw new InvalidOperationException(
				$"unrecorded Core call: {key}. Recorded: {string.Join(", ", _byKey.Keys)}");

		var recordedCall = queue.Dequeue();
		var body = recordedCall.ResponseBody;

		// Core's plain-text endpoints were recorded as a JSON string, so a string here means
		// text; handing back its raw form would give Refit a quoted copy.
		var (content, mediaType) = body?.ValueKind == JsonValueKind.String
			? (body.Value.GetString() ?? "", "text/plain")
			: (body?.GetRawText() ?? "", "application/json");

		return new HttpResponseMessage((HttpStatusCode)recordedCall.StatusCode)
		{
			Content = new StringContent(content, Encoding.UTF8, mediaType),
			// HttpClient sets this; Refit reads it to build an ApiException from a failure
			RequestMessage = request
		};
	}
}
