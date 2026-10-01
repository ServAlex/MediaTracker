using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class ApproveExternalIdsHandler(ICoreApi api, ReplyMarkupFactory markup)
	: CallbackHandler<ApproveExternalIdsData>
{
	protected override async Task HandleAsync(ApproveExternalIdsData data, CallbackContext context, CancellationToken ct)
	{
		var result = await api.ApproveTitleExternalIdResolution(data.Id, new ApproveExternalIdsDto($"telegram:{context.SenderId}"));

		// When another title already had this id approved, the two were one title and this one
		// is gone; the survivor is what the message now describes.
		var titleId = result.MergedInto ?? data.Id;
		var title = await api.GetTitle(titleId);
		var sources = await api.GetSourcesForTitle(titleId);

		var text = TitleDetailsText.Render(title, sources);
		if (result.MergedInto is not null)
			text = $"<i>Merged into this title, which already had the same id approved.</i>\n\n{text}";

		// The message the button came from is the answer: it now reads Approved, and the
		// button is gone because the markup is rebuilt from the updated title.
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: await markup.TitleDetailsMenuAsync(title, sources),
			cancellationToken: ct);
	}
}
