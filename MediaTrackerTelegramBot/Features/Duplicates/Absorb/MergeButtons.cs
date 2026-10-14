using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Features.Titles.Details;

namespace MediaTrackerTelegramBot.Features.Duplicates.Absorb;

/// <summary>Numbered as <see cref="TitlePair"/> lists them: 1 the title asked about, 2 the one picked.</summary>
public static class MergeButtons
{
	/// <param name="promptId">The prompt the pick answered, which every way out of this deletes.</param>
	public static List<List<(string Text, ReplyData Data)>> Confirmation(TitlePair pair, int promptId) =>
	[
		[
			("Merge 1 ← 2", new TitleMergeData(pair.Second.Id, pair.First.Id, promptId)),
			("Merge 1 → 2", new TitleMergeData(pair.First.Id, pair.Second.Id, promptId))
		],
		Details(pair.First.Id, pair.Second.Id),
		[("Cancel", new TitleMergeCancelData(pair.First.Id, pair.Second.Id, promptId))]
	];

	public static List<(string Text, ReplyData Data)> Details(Guid first, Guid second) =>
		[("1 details", new TitleDetailsData(first)), ("2 details", new TitleDetailsData(second))];
}
