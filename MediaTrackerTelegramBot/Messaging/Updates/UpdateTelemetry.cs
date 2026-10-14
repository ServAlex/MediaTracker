using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Messaging.Updates;

/// <summary>
/// Times each update: a span named for what the update was, and a warning in the log when it took
/// longer than <paramref name="slowThreshold"/> — which needs no dashboard to be noticed.
/// </summary>
public sealed class UpdateTelemetry(ILogger<UpdateTelemetry> logger, TimeSpan slowThreshold)
{
	public const string ActivitySourceName = "MediaTrackerTelegramBot.Updates";

	public static readonly TimeSpan DefaultSlowThreshold = TimeSpan.FromSeconds(1);

	private static readonly ActivitySource Activities = new(ActivitySourceName);

	/// <param name="queued">How long it waited before being handled, when it was queued.</param>
	public async Task TrackAsync(Update update, Func<Task> handle, TimeSpan queued = default)
	{
		var name = NameOf(update);
		using var activity = Activities.StartActivity(name, ActivityKind.Consumer);
		if (queued > TimeSpan.Zero) activity?.SetTag("update.queued_ms", (long)queued.TotalMilliseconds);
		var started = Stopwatch.GetTimestamp();

		try
		{
			await handle();
		}
		catch (Exception e)
		{
			activity?.SetStatus(ActivityStatusCode.Error, e.Message);
			throw;
		}
		finally
		{
			var elapsed = Stopwatch.GetElapsedTime(started);
			if (elapsed >= slowThreshold)
				logger.LogWarning("Slow update: {Update} took {ElapsedMs} ms", name, (long)elapsed.TotalMilliseconds);
		}
	}

	/// <summary>
	/// Coarse enough to group by: a button by its <see cref="Buttons.ReplyData"/> tag, a command by its word.
	/// Never the text a user typed.
	/// </summary>
	public static string NameOf(Update update) => update switch
	{
		{ CallbackQuery.Data: { } data } => $"callback {data.Split(':')[0]}",
		{ Message.ForwardOrigin: not null } => "forward",
		{ Message.Text: { } text } when text.StartsWith('/') => $"command {text.Split(' ')[0].Split('@')[0]}",
		{ Message.ReplyToMessage: not null } => "reply",
		{ Message: not null } => "message",
		_ => update.Type.ToString()
	};
}
