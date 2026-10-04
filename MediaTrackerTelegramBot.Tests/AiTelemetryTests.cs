using System.Diagnostics;
using MediaTracker.Ai;
using MediaTracker.Ai.Infrastructure;

namespace MediaTrackerTelegramBot.Tests;

public sealed class AiTelemetryTests
{
	[Fact]
	public async Task A_wait_on_the_rate_limit_is_a_span_of_its_own()
	{
		var spans = new List<Activity>();
		using var listener = new ActivityListener
		{
			ShouldListenTo = source => source.Name == AiTelemetry.ActivitySourceName,
			Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
			ActivityStopped = spans.Add
		};
		ActivitySource.AddActivityListener(listener);
		var throttle = new RequestThrottle(requestsPerMinute: 600); // 100 ms apart

		await throttle.WaitAsync();
		Assert.Empty(spans); // the first call does not wait

		await throttle.WaitAsync();
		var wait = Assert.Single(spans);
		Assert.Equal("rate limit wait", wait.DisplayName);
		Assert.InRange((long)wait.GetTagItem("wait_ms")!, 1, 100);
	}
}
