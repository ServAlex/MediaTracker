namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>Handles replies to one <see cref="ReplyPrompt"/>, with the title it was about.</summary>
public abstract class PromptReplyHandler(ReplyPrompt prompt) : IMessageHandler
{
	// matches on a reply rather than on a command, so it must not shadow them
	public int Order => 1;

	public bool Matches(Telegram.Bot.Types.Message message) => prompt.TitleIdOf(message) is not null;

	public Task HandleAsync(MessageContext context, CancellationToken ct) =>
		prompt.TitleIdOf(context.Message) is { } titleId ? HandleAsync(titleId, context, ct) : Task.CompletedTask;

	protected abstract Task HandleAsync(Guid titleId, MessageContext context, CancellationToken ct);
}
