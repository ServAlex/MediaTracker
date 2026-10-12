using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;
using Microsoft.Extensions.Logging;
using Telegram.Bot.Types.Enums;
using Telegram.Bot;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>The other half of <see cref="Callbacks.TitleRenameHandler"/>: the reply is the new name.</summary>
public sealed class RenameReplyHandler(
	ICoreApi api, ReplyMarkupFactory markup, TitleDetailsInList details, ILogger<RenameReplyHandler> logger)
	: PromptReplyHandler(ReplyPrompt.Rename)
{
	protected override async Task HandleAsync(Guid titleId, MessageContext context, CancellationToken ct)
	{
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

		// Answered, and the name it shows is the old one now.
		await DeletePromptAsync(context, logger, ct);

		var renamed = $"Renamed <b>{Escape(title.Name)}</b> -> <b>{Escape(context.Message.Text)}</b>";
		if (ReplyPrompt.Rename.OriginOf(context.Message) is { } origin
			&& await details.TryRedrawAsync(context.Bot, context.ChatId, origin, titleId, $"<i>{renamed}</i>", ct))
		{
			await DetailsUpdated.SayAsync(context, origin, renamed, ct);
			return;
		}

		await context.Bot.SendMessage(
			context.ChatId,
			renamed,
			parseMode: ParseMode.Html,
			replyMarkup: await markup.TitleDetailsButtonsAsync(titleId),
			cancellationToken: ct);
	}
}
