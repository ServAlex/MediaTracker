using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Duplicates;
using Refit;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class NotDuplicateHandler(ICoreApi api, DuplicateReviewPresenter presenter)
	: CallbackHandler<NotDuplicateData>
{
	protected override async Task HandleAsync(NotDuplicateData data, CallbackContext context, CancellationToken ct)
	{
		try
		{
			await api.MarkNotDuplicate(data.CandidateId, new NotDuplicateDto($"telegram:{context.SenderId}"));
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
		{
			// merged away elsewhere; the message just catches up
		}

		await ReviewMessage.ShowAsync(presenter, data.At, data.Scope, context, ct);
	}
}
