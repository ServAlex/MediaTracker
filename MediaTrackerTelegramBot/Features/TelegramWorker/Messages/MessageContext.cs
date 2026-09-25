using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>
/// What a message handler knows about the message itself. Services come from the
/// constructor; only these vary per message.
/// </summary>
/// <param name="Bot">
/// Comes from the update loop rather than from DI on purpose: capture and the tests both
/// work by substituting this client, and resolving it from the container would make them
/// silently observe nothing.
/// </param>
public sealed record MessageContext(ITelegramBotClient Bot, Message Message)
{
	public long ChatId => Message.Chat.Id;
}
