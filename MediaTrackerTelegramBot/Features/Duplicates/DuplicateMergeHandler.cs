using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Duplicates;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using MediaTrackerTelegramBot.Features.Titles.Details;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;


namespace MediaTrackerTelegramBot.Features.Duplicates;

public sealed class DuplicateMergeHandler(ICoreApi api, DuplicateReviewPresenter presenter, Keyboards keyboards)
	: CallbackHandler<DuplicateMergeData>
{
	protected override async Task HandleAsync(DuplicateMergeData data, CallbackContext context, CancellationToken ct)
	{
		// Read at press time: the pair's titles, and whether it is still waiting at all. A pair
		// resolved elsewhere is left alone and the message just catches up.
		var candidates = await api.GetDuplicates(titleId: data.Scope.TitleId, query: data.Scope.Query);
		string? note = ReviewMessage.ResolvedElsewhere;
		if (candidates.FirstOrDefault(c => c.Id == data.CandidateId) is { } candidate)
		{
			var (winner, loser) = data.KeepTitleA ? (candidate.TitleA, candidate.TitleB) : (candidate.TitleB, candidate.TitleA);
			try
			{
				await api.MergeDuplicate(candidate.Id, new MergeCandidateDto(winner.Id, $"telegram:{context.SenderId}"));
				note = null;

				// The review moves on to the next pair, so the survivor gets a message of its own.
				await context.Bot.SendMessage(
					context.ChatId,
					$"Merged <b>{Escape(loser.Name)}</b> into <b>{Escape(winner.Name)}</b>.",
					parseMode: ParseMode.Html,
					replyMarkup: await keyboards.RowAsync(TitleDetailsButtons.Row(winner.Id)),
					cancellationToken: ct);
			}
			catch (ApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
			{
				// resolved between the read and the merge
			}
		}

		await ReviewMessage.ShowAsync(presenter, data.At, data.Scope, context, ct, note);
	}
}
