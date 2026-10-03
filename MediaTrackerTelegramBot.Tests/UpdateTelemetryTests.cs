using System.Text.Json;
using MediaTrackerTelegramBot.Features.TelegramWorker;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Tests;

public sealed class UpdateTelemetryTests
{
	[Theory]
	[InlineData("""{"update_id":1,"callback_query":{"id":"1","from":{"id":1,"is_bot":false,"first_name":"T"},"chat_instance":"1","data":"tlp:2::ірумо"}}""", "callback tlp")]
	[InlineData("""{"update_id":1,"message":{"message_id":1,"date":0,"chat":{"id":1,"type":"group"},"text":"/search@my_bot секретна назва"}}""", "command /search")]
	[InlineData("""{"update_id":1,"message":{"message_id":1,"date":0,"chat":{"id":1,"type":"group"},"text":"нова назва","reply_to_message":{"message_id":2,"date":0,"chat":{"id":1,"type":"group"},"text":"Rename title"}}}""", "reply")]
	[InlineData("""{"update_id":1,"message":{"message_id":1,"date":0,"chat":{"id":1,"type":"group"},"text":"post","forward_origin":{"type":"channel","date":0,"message_id":5,"chat":{"id":-1,"type":"channel","title":"C"}}}}""", "forward")]
	public void Names_an_update_by_what_it_is_never_by_what_was_typed(string json, string expected)
	{
		var update = JsonSerializer.Deserialize<Update>(json, JsonBotAPI.Options)!;

		Assert.Equal(expected, UpdateTelemetry.NameOf(update));
	}

	[Fact]
	public async Task Warns_about_an_update_slower_than_the_threshold()
	{
		var logger = new RecordingLogger();
		var telemetry = new UpdateTelemetry(logger, TimeSpan.FromMilliseconds(50));

		await telemetry.TrackAsync(Command("/listAll"), () => Task.Delay(120));

		var warning = Assert.Single(logger.Entries);
		Assert.Equal(LogLevel.Warning, warning.Level);
		Assert.StartsWith("Slow update: command /listAll took ", warning.Message);
	}

	[Fact]
	public async Task Says_nothing_about_a_fast_update()
	{
		var logger = new RecordingLogger();
		var telemetry = new UpdateTelemetry(logger, TimeSpan.FromSeconds(5));

		await telemetry.TrackAsync(Command("/listAll"), () => Task.CompletedTask);

		Assert.Empty(logger.Entries);
	}

	private static Update Command(string text) => JsonSerializer.Deserialize<Update>(
		$$$"""{"update_id":1,"message":{"message_id":1,"date":0,"chat":{"id":1,"type":"group"},"text":"{{{text}}}"}}""",
		JsonBotAPI.Options)!;

	private sealed class RecordingLogger : ILogger<UpdateTelemetry>
	{
		public List<(LogLevel Level, string Message)> Entries { get; } = [];

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
			Entries.Add((logLevel, formatter(state, exception)));
	}
}
