using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>The other half of <see cref="Callbacks.TitleRenameHandler"/>: the reply is the new name.</summary>
public sealed class RenameReplyHandler(ICoreApi api, ReplyMarkupFactory markup) : PromptReplyHandler(ReplyPrompt.Rename)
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

		await context.Bot.SendMessage(
			context.ChatId,
			$"Renamed <b>{Escape(title.Name)}</b> -> <b>{Escape(context.Message.Text)}</b>",
			parseMode: ParseMode.Html,
			replyMarkup: await markup.TitleDetailsButtonsAsync(titleId),
			cancellationToken: ct);
	}
}
