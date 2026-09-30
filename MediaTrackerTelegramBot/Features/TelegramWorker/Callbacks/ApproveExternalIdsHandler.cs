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
		await api.ApproveTitleExternalIdResolution(data.Id, new ApproveExternalIdsDto($"telegram:{context.SenderId}"));

		var title = await api.GetTitle(data.Id);
		var sources = await api.GetSourcesForTitle(data.Id);

		// The message the button came from is the answer: it now reads Approved, and the
		// button is gone because the markup is rebuilt from the updated title.
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			TitleDetailsText.Render(title, sources),
			parseMode: ParseMode.Html,
			replyMarkup: await markup.TitleDetailsMenuAsync(title, sources),
			cancellationToken: ct);
	}
}
