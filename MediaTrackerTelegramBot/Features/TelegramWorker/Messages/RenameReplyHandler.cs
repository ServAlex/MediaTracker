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
	// matches on being a reply at all, so it must not shadow the commands
	public int Order => 1;

	public bool Matches(Message message) => message.ReplyToMessage is not null;

	public async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var repliedTo = context.Message.ReplyToMessage!;

		if (repliedTo.Text is null || !repliedTo.Text.StartsWith("Rename title ", StringComparison.CurrentCultureIgnoreCase))
			return;

		var entity = repliedTo.Entities?.First(e => e.Type == MessageEntityType.Spoiler);
		if (entity is null) return;

		var guid = Guid.Parse(repliedTo.Text[entity.Offset .. (entity.Offset + entity.Length)]);

		if (string.IsNullOrEmpty(context.Message.Text))
		{
			await context.Bot.SendMessage(context.ChatId, "Name should not be empty", cancellationToken: ct);
			return;
		}

		var title = await api.GetTitle(guid);
		await api.UpdateTitle(guid, new UpdateTitleDto(
			context.Message.Text,
			title.Status,
			title.AlternativeNames,
			title.Tags,
			title.ExternalLinks,
			title.AiringStartDate));

		await context.Bot.SendMessage(context.ChatId, "Title renamed", cancellationToken: ct);
	}
}
