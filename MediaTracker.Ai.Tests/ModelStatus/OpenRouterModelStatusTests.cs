using System.Net;
using MediaTracker.Ai.ModelStatus;
using Microsoft.Extensions.Options;

namespace MediaTracker.Ai.Tests.ModelStatus;

public sealed class OpenRouterModelStatusTests
{
	[Fact]
	public async Task Each_endpoint_gives_its_provider_status_uptimes_and_median_latency()
	{
		var handler = new Answer(HttpStatusCode.OK, """
			{"data":{"endpoints":[
				{"provider_name":"Nvidia","status":0,"uptime_last_5m":100,"uptime_last_30m":99.5,"uptime_last_1d":97,"latency_last_30m":{"p50":1367.5}},
				{"provider_name":"Quiet","status":-2,"uptime_last_5m":null,"latency_last_30m":null}
			]}}
			""");

		var endpoints = await Status(handler).GetAsync("nvidia/model:free");

		Assert.Equal(
			[
				new ModelEndpoint("Nvidia", 0, 100, 99.5, 97, TimeSpan.FromMilliseconds(1367.5)),
				new ModelEndpoint("Quiet", -2, null, null, null, null)
			],
			endpoints);
		Assert.Equal("https://openrouter.ai/api/v1/models/nvidia/model:free/endpoints", handler.Request?.RequestUri?.ToString());
		Assert.Equal("Bearer test-key", handler.Request?.Headers.Authorization?.ToString());
	}

	[Fact]
	public async Task A_model_OpenRouter_does_not_know_gives_none() =>
		Assert.Null(await Status(new Answer(HttpStatusCode.NotFound, """{"error":{"message":"Not Found","code":404}}""")).GetAsync("nvidia/gone"));

	private static OpenRouterModelStatus Status(Answer handler) => new(
		Options.Create(new AiModuleOptions { ApiKey = "test-key", Model = "m" }),
		new HttpClient(handler));

	private sealed class Answer(HttpStatusCode code, string json) : HttpMessageHandler
	{
		public HttpRequestMessage? Request { get; private set; }

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Request = request;
			return Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(json) });
		}
	}
}
