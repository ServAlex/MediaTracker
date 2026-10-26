using Telegram.Bot;
using Telegram.Bot.Requests;

namespace MediaTrackerTelegramBot.Infrastructure.Liveness;

public static class PollingHeartbeat
{
	public static readonly string FilePath = Path.Combine(Path.GetTempPath(), "alive");

	/// <summary>
	/// Touches <see cref="FilePath" /> at start and on every successful <c>getUpdates</c>, for a liveness
	/// probe on its age: polling errors are only logged, so a revoked token or a lost connection leaves
	/// the process running and idle.
	/// </summary>
	public static void AddPollingHeartbeat(this TelegramBotClient bot)
	{
		Touch();
		bot.OnApiResponseReceived += (_, args, _) =>
		{
			if (args.ApiRequestEventArgs.Request is GetUpdatesRequest && args.ResponseMessage.IsSuccessStatusCode)
			{
				Touch();
			}

			return ValueTask.CompletedTask;
		};
	}

	private static void Touch() => File.WriteAllBytes(FilePath, []);
}
