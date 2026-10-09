using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class ApproveExternalIdsHandler(ICoreApi api, ReplyMarkupFactory markup)
	: CallbackHandler<ApproveExternalIdsData>
{
	protected override async Task HandleAsync(ApproveExternalIdsData data, CallbackContext context, CancellationToken ct)
	{
		ApproveExternalIdsResultDto? result = null;
		string? note = null;
		try
		{
			result = await api.ApproveTitleExternalIdResolution(data.Id, new ApproveExternalIdsDto($"telegram:{context.SenderId}"));
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.Conflict)
		{
			// pressed twice, or re-resolved since the button was drawn; the details catch up
			note = "<i>Nothing to approve: the id is no longer a provisional match.</i>";
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
		{
			await context.Bot.EditMessageText(context.ChatId, context.MessageId, "This title no longer exists", cancellationToken: ct);
			return;
		}

		// When another title already had this id approved, the two were one title and this one
		// is gone; the survivor is what the message now describes.
		var (_, text, menu, preview) = await TitleDetailsView.LoadAsync(api, markup, result?.MergedInto ?? data.Id);
		if (result?.MergedInto is not null) note = TitleDetailsView.MergedNote;
		if (note is not null) text = $"{note}\n\n{text}";

		// The message the button came from is the answer: it now reads Approved, and the
		// button is gone because the markup is rebuilt from the updated title.
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			text,
			parseMode: ParseMode.Html,
			linkPreviewOptions: preview,
			replyMarkup: menu,
			cancellationToken: ct);
	}
}
