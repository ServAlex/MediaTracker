using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Duplicates;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class DuplicateMergeHandler(ICoreApi api, DuplicateReviewPresenter presenter)
	: CallbackHandler<DuplicateMergeData>
{
	protected override async Task HandleAsync(DuplicateMergeData data, CallbackContext context, CancellationToken ct)
	{
		// Read at press time: the pair's titles, and whether it is still waiting at all. A pair
		// resolved elsewhere is left alone and the message just catches up.
		var candidates = await api.GetDuplicates(titleId: data.Scope.TitleId, query: data.Scope.Query);
		if (candidates.FirstOrDefault(c => c.Id == data.CandidateId) is { } candidate)
		{
			var winner = data.KeepTitleA ? candidate.TitleA.Id : candidate.TitleB.Id;
			try
			{
				await api.MergeDuplicate(candidate.Id, new MergeCandidateDto(winner, $"telegram:{context.SenderId}"));
			}
			catch (ApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
			{
				// resolved between the read and the merge
			}
		}

		await ReviewMessage.ShowAsync(presenter, data.At, data.Scope, context, ct);
	}
}
