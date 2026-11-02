using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace MediaTracker.Ai.ModelStatus;

/// <summary>Reads a model's endpoints from OpenRouter, which costs no request of the quota.</summary>
internal sealed class OpenRouterModelStatus(IOptions<AiModuleOptions> options, HttpClient http) : IModelStatus
{
	public async Task<IReadOnlyList<ModelEndpoint>?> GetAsync(string model, CancellationToken cancellationToken = default)
	{
		var settings = options.Value;
		using var request = new HttpRequestMessage(
			HttpMethod.Get, new Uri($"{settings.BaseUrl.ToString().TrimEnd('/')}/models/{model}/endpoints"));
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);

		using var response = await http.SendAsync(request, cancellationToken);
		if (response.StatusCode == HttpStatusCode.NotFound) return null;
		response.EnsureSuccessStatusCode();
		using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);

		if (!json.RootElement.TryGetProperty("data", out var data)
			|| !data.TryGetProperty("endpoints", out var endpoints)
			|| endpoints.ValueKind != JsonValueKind.Array)
			return null;

		return [.. endpoints.EnumerateArray().Select(e => new ModelEndpoint(
			e.TryGetProperty("provider_name", out var provider) ? provider.GetString() ?? "unknown" : "unknown",
			e.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.Number ? status.GetInt32() : 0,
			Number(e, "uptime_last_5m"),
			Number(e, "uptime_last_30m"),
			Number(e, "uptime_last_1d"),
			e.TryGetProperty("latency_last_30m", out var latency) && Number(latency, "p50") is { } p50
				? TimeSpan.FromMilliseconds(p50)
				: null))];
	}

	private static double? Number(JsonElement element, string name) =>
		element.ValueKind == JsonValueKind.Object
		&& element.TryGetProperty(name, out var value)
		&& value.ValueKind == JsonValueKind.Number
			? value.GetDouble()
			: null;
}
