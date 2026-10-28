using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Features.Duplicates;
using MediaTrackerTelegramBot.Features.Duplicates.Verdicts;
using MediaTrackerTelegramBot.Features.ExternalIds;
using MediaTrackerTelegramBot.Features.Sources;
using MediaTrackerTelegramBot.Features.Titles.Extras;
using MediaTrackerTelegramBot.Features.Titles.Rename;
using MediaTrackerTelegramBot.Features.Titles.Status;
using MediaTrackerTelegramBot.Features.Titles.Tags;

namespace MediaTrackerTelegramBot.Features.Titles.Details;

/// <summary>The buttons under a title's details.</summary>
public static class TitleDetailsMenu
{
	/// <param name="candidates">Pending duplicate candidates involving the title.</param>
	/// <param name="verdicts">"Not a duplicate" verdicts involving the title.</param>
	/// <param name="from">The list the details were opened from: the id buttons come back to it.</param>
	/// <param name="footer">A last row, the steps through that list.</param>
	public static List<List<(string Text, ReplyData Data)>> Rows(
		TitleDto title, List<TitleSourceDto> sources, int candidates, int verdicts,
		ListPosition? from = null, List<(string Text, ReplyData Data)>? footer = null)
	{
		List<List<(string, ReplyData)>> rows =
		[
			[("Set status ...", new DetailsSetStatusMenuData(title.Id, from))],
			[("Rename ...", new TitleRenameData(title.Id, from)), ("Add tag ...", new AddTagData(title.Id, from))]
		];

		List<(string, ReplyData)> ids = [];

		// Nothing to approve unless the resolver guessed and no one has confirmed it yet.
		if (title.ExternalIds.State == ResolutionState.Provisional)
			ids.Add(("Approve ids", new ApproveExternalIdsData(title.Id, from)));

		// A wrong guess, or none at all, can be overruled until someone has approved the id.
		if (title.ExternalIds.State != ResolutionState.Approved)
			ids.Add(("Set External ID", new SetExternalIdData(title.Id, from)));

		if (ids.Count > 0)
			rows.Add(ids);

		rows.Add([("Add source ...", new AddSourceData(title.Id, from))]);
		rows.Add([("Extras", new TitleExtrasData(title.Id, from))]);

		if (sources.Count > 1)
		{
			rows.Add([("Select primary source", new PrimarySourceMenuData(title.Id, from))]);
			rows.Add([("Split off source ...", new SplitSourceMenuData(title.Id, from))]);
		}

		if (candidates > 0)
			rows.Add([($"Review duplicate candidates ({candidates})",
				new DuplicateReviewStartData(new ReviewScope(title.Id, null)))]);

		if (verdicts > 0)
			rows.Add([($"Not-duplicate verdicts ({verdicts})", new VerdictReviewStartData(title.Id))]);

		if (footer is not null)
			rows.Add(footer);

		return rows;
	}
}
