using System.Text;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>Two titles shown side by side in a review message, numbered 1 and 2 alphabetically.</summary>
public sealed record TitlePair(TitleDto First, TitleDto Second)
{
	public static async Task<TitlePair> LoadAsync(ICoreApi api, Guid a, Guid b)
	{
		var titles = new[] { await api.GetTitle(a), await api.GetTitle(b) }
			.OrderBy(t => t.Shown(), Alphabetical.Comparer)
			.ToList();
		return new TitlePair(titles[0], titles[1]);
	}

	/// <param name="sourceOnOwnLine">The AniList id and the source on lines of their own, not joined by " · ".</param>
	public void AppendTo(StringBuilder text, bool sourceOnOwnLine = false)
	{
		foreach (var (title, number) in new[] { (First, 1), (Second, 2) })
		{
			text.AppendLine($"{number}. <b>{Escape(title.Shown())}</b>");
			foreach (var line in Describe(title, sourceOnOwnLine))
				text.AppendLine($"    {Escape(line)}");
		}
	}

	public List<(string Text, ReplyData Data)> DetailsRow() =>
	[
		("First title details", new TitleDetailsData(First.Id)),
		("Second title details", new TitleDetailsData(Second.Id))
	];

	private static IEnumerable<string> Describe(TitleDto title, bool sourceOnOwnLine)
	{
		var id = title.ExternalIds is { AniListId: { } aniListId, State: var state }
			? $"AniList {aniListId} ({state})"
			: "no AniList id";

		if (title.MainSourceName is not { } source) return [id];
		return sourceOnOwnLine ? [id, source] : [$"{id} · {source}"];
	}
}
