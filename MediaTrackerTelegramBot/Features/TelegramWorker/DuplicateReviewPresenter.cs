using System.Text;
using MediaTrackerContracts;
using MediaTrackerContracts.Duplicates;
using MediaTrackerContracts.Titles;
using Telegram.Bot.Types.ReplyMarkups;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// One duplicate candidate as a message: both titles, why they look alike, and buttons to step
/// through the rest of the list.
/// </summary>
public sealed class DuplicateReviewPresenter(ICoreApi api, ReplyMarkupFactory markup)
{
	public async Task<(string Text, InlineKeyboardMarkup? Markup)> RenderAsync(int at, ReviewScope scope)
	{
		var candidates = await api.GetDuplicates(titleId: scope.TitleId, query: scope.Query);
		if (candidates.Count == 0) return ("No duplicate candidates left.", null);

		// The list may have shrunk since the button was drawn.
		at = Math.Clamp(at, 0, candidates.Count - 1);
		var candidate = candidates[at];

		var titles = new[] { await api.GetTitle(candidate.TitleA.Id), await api.GetTitle(candidate.TitleB.Id) }
			.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
			.ToList();

		var text = new StringBuilder();
		text.AppendLine($"<b>Duplicate candidate {at + 1} of {candidates.Count}</b> · {candidate.Tier} ({candidate.Score})");
		if (scope.Query is { } query) text.AppendLine($"Matching “{Escape(query)}”");
		text.AppendLine();
		foreach (var (title, number) in titles.Select((t, i) => (t, i + 1)))
		{
			text.AppendLine($"{number}. <b>{Escape(title.Name)}</b>");
			text.AppendLine($"    {Escape(Describe(title))}");
		}

		text.AppendLine();
		text.AppendLine("Why:");
		foreach (var evidence in candidate.Evidence)
			text.AppendLine($"{evidence.Weight:+#;-#;0} {Escape(evidence.Detail)}");

		// Arrows point at the survivor; the button names it by its side of the stored pair.
		var firstIsA = titles[0].Id == candidate.TitleA.Id;

		List<List<(string Text, ReplyData Data)>> rows =
		[
			[
				("Merge 1 ← 2", new DuplicateMergeData(candidate.Id, KeepTitleA: firstIsA, at, scope)),
				("Merge 1 → 2", new DuplicateMergeData(candidate.Id, KeepTitleA: !firstIsA, at, scope))
			],
			[("Not a duplicate", new NotDuplicateData(candidate.Id, at, scope))],
			[
				("First title details", new TitleDetailsData(titles[0].Id)),
				("Second title details", new TitleDetailsData(titles[1].Id))
			],
			Pager.Row(at, candidates.Count, position => new DuplicatePageData(position, scope))
		];

		return (text.ToString(), await markup.KeyboardAsync(rows));
	}

	private static string Describe(TitleDto title)
	{
		var id = title.ExternalIds is { AniListId: { } aniListId, State: var state }
			? $"AniList {aniListId} ({state})"
			: "no AniList id";

		return title.MainSourceName is { } source ? $"{id} · {source}" : id;
	}
}
