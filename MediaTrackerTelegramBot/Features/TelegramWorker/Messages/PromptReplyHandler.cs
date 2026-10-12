using Microsoft.Extensions.Logging;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>Handles replies to one <see cref="ReplyPrompt"/>, with the title it was about.</summary>
public abstract class PromptReplyHandler(ReplyPrompt prompt) : IMessageHandler
{
	// matches on a reply rather than on a command, so it must not shadow them
	public int Order => 1;

	/// <summary>Whether a prompt about several titles is this handler's, not only one about one.</summary>
	protected virtual bool AcceptsSeveral => false;

	public bool Matches(Telegram.Bot.Types.Message message) => TitleIdsOf(message) is not null;

	public Task HandleAsync(MessageContext context, CancellationToken ct) =>
		TitleIdsOf(context.Message) is { } titleIds ? HandleAsync(titleIds, context, ct) : Task.CompletedTask;

	protected virtual Task HandleAsync(IReadOnlyList<Guid> titleIds, MessageContext context, CancellationToken ct) =>
		HandleAsync(titleIds[0], context, ct);

	protected abstract Task HandleAsync(Guid titleId, MessageContext context, CancellationToken ct);

	private IReadOnlyList<Guid>? TitleIdsOf(Telegram.Bot.Types.Message message) =>
		prompt.TitleIdsOf(message) is { } ids && (ids.Count == 1 || AcceptsSeveral) ? ids : null;

	/// <summary>Once answered, the prompt is only clutter: it goes.</summary>
	protected static async Task DeletePromptAsync(MessageContext context, ILogger logger, CancellationToken ct)
	{
		try
		{
			await context.Bot.DeleteMessage(context.ChatId, context.Message.ReplyToMessage!.MessageId, ct);
		}
		catch (Telegram.Bot.Exceptions.ApiRequestException e)
		{
			// already deleted, or too old to delete
			logger.LogInformation(e, "could not delete an answered prompt");
		}
	}
}
