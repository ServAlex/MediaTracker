using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>
/// Handles one kind of message. The dispatcher runs the first whose <see cref="Matches"/>
/// holds, which is what the else-if chain this replaces did.
/// </summary>
public interface IMessageHandler
{
	/// <summary>
	/// Ordering only matters against a handler that could match the same message. A
	/// <see cref="PromptReplyHandler"/> matches a reply whatever its text, so it sits after
	/// the commands; the commands are mutually exclusive and share the default.
	/// </summary>
	int Order => 0;

	bool Matches(Message message);

	Task HandleAsync(MessageContext context, CancellationToken ct);
}

/// <param name="description">What the command menu shows beside it.</param>
/// <param name="parameters">What may follow the command, as /help shows it: "name", "[name]".</param>
public abstract class CommandHandler(string command, string description, string? parameters = null) : IMessageHandler
{
	public string Command => command;

	public string Description => description;

	/// <summary>The command as /help lists it.</summary>
	public string Usage => parameters is null ? command : $"{command} {parameters}";

	/// <summary>Whether /help lists it at all.</summary>
	public virtual bool Listed => true;

	/// <summary>
	/// Whether the command menu offers it when "/" is typed: only the groups and /help, so the
	/// menu fits on screen. The rest are reached through a group.
	/// </summary>
	public virtual bool Suggested => false;

	public bool Matches(Message message) =>
		string.Equals(CommandOf(message), command, StringComparison.CurrentCultureIgnoreCase);

	public abstract Task HandleAsync(MessageContext context, CancellationToken ct);

	/// <summary>Everything after the command word, empty when there is none.</summary>
	protected static string Arguments(Message message)
	{
		var text = message.Text ?? "";
		var space = text.IndexOf(' ');

		return space < 0 ? "" : text[(space + 1)..].Trim();
	}

	// In a group Telegram addresses the command to the bot: "/search@my_bot terms".
	private static string? CommandOf(Message message)
	{
		if (message.Text is not { } text || !text.StartsWith('/')) return null;

		var space = text.IndexOf(' ');
		var word = space < 0 ? text : text[..space];
		var addressed = word.IndexOf('@');

		return addressed < 0 ? word : word[..addressed];
	}
}
