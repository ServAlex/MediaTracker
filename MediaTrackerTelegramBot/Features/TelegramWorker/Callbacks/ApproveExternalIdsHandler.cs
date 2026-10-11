using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Refit;
using Telegram.Bot;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class ApproveExternalIdsHandler(ICoreApi api, TitleDetailsInList details)
	: CallbackHandler<ApproveExternalIdsData>
{
	protected override async Task HandleAsync(ApproveExternalIdsData data, CallbackContext context, CancellationToken ct)
	{
		// Read first for its name: in a list the message may go on to show another title.
		TitleDto title;
		ApproveExternalIdsResultDto? result = null;
		string note;
		try
		{
			title = await api.GetTitle(data.Id);
			result = await api.ApproveTitleExternalIdResolution(data.Id, new ApproveExternalIdsDto($"telegram:{context.SenderId}"));
			note = $"<i>Approved the AniList id of {Escape(title.Shown())}.</i>";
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

		// The message the button came from is the answer: it now reads Approved, and the button
		// is gone because the markup is rebuilt from the updated title. In a list of titles
		// waiting for approval it has left the list, and the message moves on to the next.
		var message = await details.AfterIdChangeAsync(data.Id, result?.MergedInto, data.In, note);
		await message.EditAsync(context.Bot, context.ChatId, context.MessageId, ct);
	}
}
