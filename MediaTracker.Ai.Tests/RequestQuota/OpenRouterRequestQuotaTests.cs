using System.Net;
using MediaTracker.Ai.RequestQuota;
using Microsoft.Extensions.Options;

namespace MediaTracker.Ai.Tests.RequestQuota;

public sealed class OpenRouterRequestQuotaTests
{
	[Fact]
	public async Task The_daily_free_requests_come_from_the_key_endpoint_and_reset_at_midnight_UTC()
	{
		var handler = new Answer("""{"data":{"usage":0,"free_model_daily_requests":{"used":102,"limit":1000,"remaining":898}}}""");

		var daily = await Quota(handler).GetAsync();

		Assert.Equal(new DailyRequests(102, 1000, 898, new DateTimeOffset(2026, 10, 29, 0, 0, 0, TimeSpan.Zero)), daily);
		Assert.Equal("https://openrouter.ai/api/v1/key", handler.Request?.RequestUri?.ToString());
		Assert.Equal("Bearer test-key", handler.Request?.Headers.Authorization?.ToString());
	}

	[Fact]
	public async Task A_key_without_a_daily_free_quota_gives_none() =>
		Assert.Null(await Quota(new Answer("""{"data":{"usage":0}}""")).GetAsync());

	private static OpenRouterRequestQuota Quota(Answer handler) => new(
		Options.Create(new AiModuleOptions { ApiKey = "test-key", Model = "m" }),
		new HttpClient(handler),
		new At(new DateTimeOffset(2026, 10, 28, 17, 45, 0, TimeSpan.Zero)));

	private sealed class At(DateTimeOffset now) : TimeProvider
	{
		public override DateTimeOffset GetUtcNow() => now;
	}

	private sealed class Answer(string json) : HttpMessageHandler
	{
		public HttpRequestMessage? Request { get; private set; }

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Request = request;
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
		}
	}
}
