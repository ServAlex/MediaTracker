using System.Diagnostics;
using MediaTrackerTelegramBot.Infrastructure.Telemetry;
using OpenTelemetry.Instrumentation.Http;

namespace MediaTrackerTelegramBot.Tests;

public sealed class TelegramUrlTests
{
	[Theory]
	[InlineData("https://api.telegram.org/bot123456:ABC-def_GHI/editMessageText", "https://api.telegram.org/bot<redacted>/editMessageText")]
	[InlineData("https://api.telegram.org/bot123456:ABC/getUpdates?offset=5", "https://api.telegram.org/bot<redacted>/getUpdates?offset=5")]
	public void Drops_the_token_from_a_Bot_API_url(string url, string expected)
	{
		Assert.Equal(expected, TelegramUrl.Redact(url));
	}

	[Fact]
	public void The_bots_http_tracing_records_Telegram_calls_without_the_token()
	{
		var options = new HttpClientTraceInstrumentationOptions();
		TelemetryDiExtensions.RedactTelegramToken(options);
		using var activity = new Activity("POST");
		activity.SetTag("url.full", "https://api.telegram.org/bot123456:SECRET/sendMessage");

		options.EnrichWithHttpRequestMessage!(activity,
			new HttpRequestMessage(HttpMethod.Post, "https://api.telegram.org/bot123456:SECRET/sendMessage"));

		Assert.Equal("https://api.telegram.org/bot<redacted>/sendMessage", activity.GetTagItem("url.full"));
	}
}
