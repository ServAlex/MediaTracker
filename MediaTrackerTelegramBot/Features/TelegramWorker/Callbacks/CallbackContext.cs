using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>
/// What a callback handler knows about the press itself. Services come from the
/// constructor; only these vary per press.
/// </summary>
/// <param name="Bot">
/// Comes from the update loop rather than from DI on purpose: capture and the tests both
/// work by substituting this client, and resolving it from the container would make them
/// silently observe nothing.
/// </param>
public sealed record CallbackContext(
	ITelegramBotClient Bot,
	long ChatId,
	string ChatName,
	string CallbackQueryId,
	long SenderId,
	int MessageId);
