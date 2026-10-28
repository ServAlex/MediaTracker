using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace MediaTracker.Ai.RequestQuota;

/// <summary>Reads the quota from OpenRouter's key endpoint, which costs no request of it.</summary>
internal sealed class OpenRouterRequestQuota(IOptions<AiModuleOptions> options, HttpClient http, TimeProvider time) : IRequestQuota
{
	public async Task<DailyRequests?> GetAsync(CancellationToken cancellationToken = default)
	{
		var settings = options.Value;
		using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(settings.BaseUrl.ToString().TrimEnd('/') + "/key"));
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);

		using var response = await http.SendAsync(request, cancellationToken);
		response.EnsureSuccessStatusCode();
		using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);

		if (!json.RootElement.TryGetProperty("data", out var data)
			|| !data.TryGetProperty("free_model_daily_requests", out var daily)
			|| daily.ValueKind != JsonValueKind.Object)
			return null;

		// The free day ends at midnight UTC, as a 429's X-RateLimit-Reset says; this endpoint does not.
		var now = time.GetUtcNow();
		var midnight = new DateTimeOffset(now.UtcDateTime.Date.AddDays(1), TimeSpan.Zero);

		return new DailyRequests(
			daily.GetProperty("used").GetInt32(),
			daily.GetProperty("limit").GetInt32(),
			daily.GetProperty("remaining").GetInt32(),
			midnight);
	}
}
