using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Telegram.Bot;
using Telegram.Bot.Types;
using MediaTrackerTelegramBot.Features.Releases;
using MediaTrackerTelegramBot.Messaging.Updates;

namespace MediaTrackerTelegramBot.Tests;

public sealed class UpdateLanesTests
{
	private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

	[Fact]
	public async Task A_button_is_handled_while_a_forward_is_still_running()
	{
		var forwardStarted = new TaskCompletionSource();
		var releaseForward = new TaskCompletionSource();
		var buttonHandled = new TaskCompletionSource();
		var lanes = Lanes((update, _) =>
		{
			if (TelegramWorkerUpdateHandler.IsForwardedRelease(update))
			{
				forwardStarted.SetResult();
				return releaseForward.Task;
			}
			buttonHandled.SetResult();
			return Task.CompletedTask;
		});
		using var stop = new CancellationTokenSource();
		var running = lanes.RunForwardsAsync(stop.Token);

		await lanes.DispatchAsync(null!, Forward(1), CancellationToken.None);
		await forwardStarted.Task.WaitAsync(Patience);
		await lanes.DispatchAsync(null!, Button(), CancellationToken.None);

		await buttonHandled.Task.WaitAsync(Patience);
		releaseForward.SetResult();
		await stop.CancelAsync();
		await running;
	}

	[Fact]
	public async Task Forwards_are_handled_one_at_a_time_and_each_reports_its_wait()
	{
		var handled = new List<int>();
		var queuedFor = new List<TimeSpan>();
		var concurrent = 0;
		var mostConcurrent = 0;
		var allDone = new TaskCompletionSource();
		var lanes = Lanes(async (update, queued) =>
		{
			mostConcurrent = Math.Max(mostConcurrent, Interlocked.Increment(ref concurrent));
			await Task.Delay(30);
			lock (handled) { handled.Add(update.Message!.MessageId); queuedFor.Add(queued); }
			Interlocked.Decrement(ref concurrent);
			if (handled.Count == 3) allDone.SetResult();
		});
		using var stop = new CancellationTokenSource();

		foreach (var id in new[] { 1, 2, 3 })
			await lanes.DispatchAsync(null!, Forward(id), CancellationToken.None);
		var running = lanes.RunForwardsAsync(stop.Token);
		await allDone.Task.WaitAsync(Patience);

		Assert.Equal(1, mostConcurrent);
		Assert.Equal([1, 2, 3], handled);
		// the third waited behind two others, so its wait is at least their handling time
		Assert.True(queuedFor[2] >= TimeSpan.FromMilliseconds(50), $"third waited {queuedFor[2]}");
		await stop.CancelAsync();
		await running;
	}

	[Fact]
	public async Task A_forward_that_fails_is_reported_and_the_next_one_runs()
	{
		var reported = new List<Exception>();
		var secondHandled = new TaskCompletionSource();
		var lanes = new UpdateLanes(
			(_, update, _, _) => update.Message!.MessageId == 1
				? throw new InvalidOperationException("broken post")
				: Task.Run(secondHandled.SetResult),
			(_, e, _) => { reported.Add(e); return Task.CompletedTask; },
			NullLogger.Instance);
		using var stop = new CancellationTokenSource();
		var running = lanes.RunForwardsAsync(stop.Token);

		await lanes.DispatchAsync(null!, Forward(1), CancellationToken.None);
		await lanes.DispatchAsync(null!, Forward(2), CancellationToken.None);

		await secondHandled.Task.WaitAsync(Patience);
		Assert.Equal("broken post", Assert.Single(reported).Message);
		await stop.CancelAsync();
		await running;
	}

	[Fact]
	public async Task Counts_forwards_waiting_being_handled_handled_and_failed()
	{
		var queue = new ForwardQueue();
		var release = new TaskCompletionSource();
		var thirdDone = new TaskCompletionSource();
		var lanes = new UpdateLanes(
			async (_, update, _, _) =>
			{
				if (update.Message!.MessageId == 1) await release.Task;
				if (update.Message!.MessageId == 2) throw new InvalidOperationException("broken post");
				if (update.Message!.MessageId == 3) thirdDone.SetResult();
			},
			(_, _, _) => Task.CompletedTask,
			NullLogger.Instance,
			queue);
		using var stop = new CancellationTokenSource();
		var running = lanes.RunForwardsAsync(stop.Token);

		foreach (var id in new[] { 1, 2, 3 })
			await lanes.DispatchAsync(null!, Forward(id), CancellationToken.None);
		await WaitUntil(() => queue.Handling);
		Assert.Equal((2, true, 0), (queue.Waiting, queue.Handling, queue.Handled));

		release.SetResult();
		await thirdDone.Task.WaitAsync(Patience);
		await WaitUntil(() => queue.Handled == 3);
		Assert.Equal((0, false, 3, 1), (queue.Waiting, queue.Handling, queue.Handled, queue.Failed));
		await stop.CancelAsync();
		await running;
	}

	[Fact]
	public async Task Dropping_empties_the_queue_but_lets_the_running_forward_finish()
	{
		var queue = new ForwardQueue();
		var handled = new List<int>();
		var firstStarted = new TaskCompletionSource();
		var releaseFirst = new TaskCompletionSource();
		var laterHandled = new TaskCompletionSource();
		var lanes = new UpdateLanes(
			async (_, update, _, _) =>
			{
				var id = update.Message!.MessageId;
				if (id == 1)
				{
					firstStarted.SetResult();
					await releaseFirst.Task;
				}
				lock (handled) handled.Add(id);
				if (id == 4) laterHandled.SetResult();
			},
			(_, _, _) => Task.CompletedTask,
			NullLogger.Instance,
			queue);
		using var stop = new CancellationTokenSource();
		var running = lanes.RunForwardsAsync(stop.Token);

		foreach (var id in new[] { 1, 2, 3 })
			await lanes.DispatchAsync(null!, Forward(id), CancellationToken.None);
		await firstStarted.Task.WaitAsync(Patience);

		Assert.Equal(2, queue.Drop());
		Assert.Equal(0, queue.Waiting);

		releaseFirst.SetResult();
		await lanes.DispatchAsync(null!, Forward(4), CancellationToken.None);
		await laterHandled.Task.WaitAsync(Patience);
		Assert.Equal([1, 4], handled);
		await stop.CancelAsync();
		await running;
	}

	private static async Task WaitUntil(Func<bool> condition)
	{
		var deadline = DateTime.UtcNow + Patience;
		while (!condition() && DateTime.UtcNow < deadline) await Task.Delay(10);
		Assert.True(condition());
	}

	[Fact]
	public async Task Stopping_says_how_many_forwards_were_left_unhandled()
	{
		var logger = new RecordingLogger();
		var firstStarted = new TaskCompletionSource();
		using var stop = new CancellationTokenSource();
		var lanes = new UpdateLanes(
			async (_, _, _, ct) => { firstStarted.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); },
			(_, _, _) => Task.CompletedTask,
			logger);
		var running = lanes.RunForwardsAsync(stop.Token);

		foreach (var id in new[] { 1, 2, 3 })
			await lanes.DispatchAsync(null!, Forward(id), CancellationToken.None);
		await firstStarted.Task.WaitAsync(Patience);
		await stop.CancelAsync();
		await running;

		Assert.Equal("Stopping with 2 forwarded release(s) still queued; forward them again.", Assert.Single(logger.Messages));
	}

	private sealed class RecordingLogger : ILogger
	{
		public List<string> Messages { get; } = [];

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
			Messages.Add(formatter(state, exception));
	}

	private static UpdateLanes Lanes(Func<Update, TimeSpan, Task> handle) =>
		new((_, update, queued, _) => handle(update, queued), (_, _, _) => Task.CompletedTask, NullLogger.Instance);

	private static Update Forward(int messageId) => Parse(
		"{\"update_id\":" + messageId + ",\"message\":{\"message_id\":" + messageId +
		",\"date\":0,\"chat\":{\"id\":1,\"type\":\"group\"},\"text\":\"post\",\"forward_origin\":" +
		"{\"type\":\"channel\",\"date\":0,\"message_id\":" + messageId +
		",\"chat\":{\"id\":-1,\"type\":\"channel\",\"title\":\"C\",\"username\":\"c\"}}}}");

	private static Update Button() => Parse("""
		{"update_id":99,"callback_query":{"id":"1","from":{"id":1,"is_bot":false,"first_name":"T"},"chat_instance":"1","data":"tlp:1::"}}
		""");

	private static Update Parse(string json) => JsonSerializer.Deserialize<Update>(json, JsonBotAPI.Options)!;
}
