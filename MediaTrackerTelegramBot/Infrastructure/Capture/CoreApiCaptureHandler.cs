using System.Text.Json;
using System.Text.Json.Nodes;

namespace MediaTrackerTelegramBot.Infrastructure.Capture;

/// <summary>
/// Records every Core exchange. A replayed test serves these back in place of Core, so the
/// handler sees the data it really saw.
/// </summary>
public sealed class CoreApiCaptureHandler : DelegatingHandler
{
	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var response = await base.SendAsync(request, cancellationToken);

		var session = CaptureSession.Current;
		if (session is null) return response;

		var requestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
		var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

		session.AddCoreCall(new JsonObject
		{
			["method"] = request.Method.Method,
			["path"] = request.RequestUri?.PathAndQuery,
			["requestBody"] = AsJson(requestBody),
			["statusCode"] = (int)response.StatusCode,
			["responseBody"] = AsJson(responseBody)
		});

		return response;
	}

	private static JsonNode? AsJson(string? raw)
	{
		if (string.IsNullOrEmpty(raw)) return null;

		try
		{
			return JsonNode.Parse(raw);
		}
		catch (JsonException)
		{
			return JsonValue.Create(raw);
		}
	}
}
