using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Duplicates;
using Refit;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Duplicates;

public sealed class NotDuplicateHandler(ICoreApi api, DuplicateReviewPresenter presenter)
	: CallbackHandler<NotDuplicateData>
{
	public const string NotDuplicateNote = "<i>Marked not a duplicate.</i>";

	protected override async Task HandleAsync(NotDuplicateData data, CallbackContext context, CancellationToken ct)
	{
		var note = NotDuplicateNote;
		try
		{
			await api.MarkNotDuplicate(data.CandidateId, new NotDuplicateDto($"telegram:{context.SenderId}"));
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
		{
			// merged away elsewhere; the message just catches up
			note = ReviewMessage.ResolvedElsewhere;
		}

		await ReviewMessage.ShowAsync(presenter, data.At, data.Scope, context, ct, note);
	}
}
