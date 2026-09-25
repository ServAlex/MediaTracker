using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>
/// The other half of <see cref="Callbacks.TitleRenameHandler"/>: the prompt carries the id
/// in a spoiler, and this reads it back out of the message being replied to.
/// </summary>
public sealed class RenameReplyHandler(ICoreApi api) : IMessageHandler
{
	private const string Prompt = "Rename title ";

	// matches on a reply rather than on a command, so it must not shadow them
	public int Order => 1;

	/// <summary>
	/// A reply only counts when it answers a prompt this bot sent. Anything else — a reply
	/// to another message, a prompt with no spoiler, a spoiler holding something other than
	/// an id — is not a rename, and no handler takes it.
	/// </summary>
	public bool Matches(Message message) => TitleId(message) is not null;

	public async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		if (TitleId(context.Message) is not { } titleId) return;

		if (string.IsNullOrEmpty(context.Message.Text))
		{
			await context.Bot.SendMessage(context.ChatId, "Name should not be empty", cancellationToken: ct);
			return;
		}

		var title = await api.GetTitle(titleId);
		await api.UpdateTitle(titleId, new UpdateTitleDto(
			context.Message.Text,
			title.Status,
			title.AlternativeNames,
			title.Tags,
			title.ExternalLinks,
			title.AiringStartDate));

		await context.Bot.SendMessage(context.ChatId, "Title renamed", cancellationToken: ct);
	}

	private static Guid? TitleId(Message message)
	{
		if (message.ReplyToMessage is not { Text: { } prompt } repliedTo) return null;
		if (!prompt.StartsWith(Prompt, StringComparison.CurrentCultureIgnoreCase)) return null;

		if (repliedTo.Entities?.FirstOrDefault(e => e.Type == MessageEntityType.Spoiler) is not { } spoiler)
			return null;

		var end = spoiler.Offset + spoiler.Length;
		if (spoiler.Offset < 0 || end > prompt.Length) return null;

		return Guid.TryParse(prompt[spoiler.Offset..end], out var titleId) ? titleId : null;
	}
}
