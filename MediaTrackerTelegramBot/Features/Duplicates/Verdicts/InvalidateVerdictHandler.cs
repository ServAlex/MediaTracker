using System.Net;
using MediaTrackerContracts;
using Refit;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Duplicates.Verdicts;

/// <summary>
/// Undoes a "not a duplicate" given by mistake. Core re-runs detection for both titles, so the
/// pair comes back as a candidate by the normal route if it still scores.
/// </summary>
public sealed class InvalidateVerdictHandler(ICoreApi api, VerdictReviewPresenter presenter)
	: CallbackHandler<InvalidateVerdictData>
{
	protected override async Task HandleAsync(InvalidateVerdictData data, CallbackContext context, CancellationToken ct)
	{
		var note = "<i>Verdict undone: the pair may be proposed again.</i>";
		try
		{
			await api.InvalidateVerdict(data.VerdictId);
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
		{
			// already undone; the message just catches up
			note = ReviewMessage.ResolvedElsewhere;
		}

		var (text, keyboard) = await presenter.RenderAsync(data.At, data.TitleId);
		await ReviewMessage.EditAsync(text, keyboard, context, ct, note);
	}
}
