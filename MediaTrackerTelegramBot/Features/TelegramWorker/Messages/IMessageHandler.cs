using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>
/// Handles one kind of message. The dispatcher runs the first whose <see cref="Matches"/>
/// holds, which is what the else-if chain this replaces did.
/// </summary>
public interface IMessageHandler
{
	/// <summary>
	/// Ordering only matters against a handler that could match the same message.
	/// <see cref="RenameReplyHandler"/> matches any reply whatever its text, so it sits
	/// last; the commands are mutually exclusive and share the default.
	/// </summary>
	int Order => 0;

	bool Matches(Message message);

	Task HandleAsync(MessageContext context, CancellationToken ct);
}

public abstract class CommandHandler(string command) : IMessageHandler
{
	public bool Matches(Message message) =>
		message.Text?.StartsWith(command, StringComparison.CurrentCultureIgnoreCase) == true;

	public abstract Task HandleAsync(MessageContext context, CancellationToken ct);
}
