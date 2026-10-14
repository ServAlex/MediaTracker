using MediaTrackerContracts;
using MediaTrackerContracts.Duplicates;
using MediaTrackerTelegramBot.Features.Titles.Tags;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Duplicates;

/// <summary>"Not a duplicate", then the add-tag prompt for both titles, numbered as the review showed them.</summary>
public sealed class NotDuplicateAddTagHandler(ICoreApi api, DuplicateReviewPresenter presenter, AddTagPrompt prompt)
	: CallbackHandler<NotDuplicateAddTagData>
{
	protected override async Task HandleAsync(NotDuplicateAddTagData data, CallbackContext context, CancellationToken ct)
	{
		var candidates = await api.GetDuplicates(titleId: data.Scope.TitleId, query: data.Scope.Query);

		// Merged away elsewhere: nothing to mark or tag, the message just catches up.
		var note = ReviewMessage.ResolvedElsewhere;
		if (candidates.FirstOrDefault(c => c.Id == data.CandidateId) is { } candidate)
		{
			note = NotDuplicateHandler.NotDuplicateNote;
			await api.MarkNotDuplicate(candidate.Id, new NotDuplicateDto($"telegram:{context.SenderId}"));

			var pair = await TitlePair.LoadAsync(api, candidate.TitleA.Id, candidate.TitleB.Id);
			await prompt.SendAsync(context.Bot, context.ChatId, [pair.First, pair.Second], ct);
		}

		await ReviewMessage.ShowAsync(presenter, data.At, data.Scope, context, ct, note);
	}
}
