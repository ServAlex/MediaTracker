using System.Text;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Messaging;
using MediaTrackerTelegramBot.Messaging.Buttons;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;
using MediaTrackerTelegramBot.Features.Titles.Details;

namespace MediaTrackerTelegramBot.Features.Duplicates;

/// <summary>Two titles shown side by side in a review message, numbered 1 and 2 alphabetically.</summary>
public sealed record TitlePair(TitleDto First, TitleDto Second)
{
	public static async Task<TitlePair> LoadAsync(ICoreApi api, Guid a, Guid b)
	{
		var titles = new[] { await api.GetTitle(a), await api.GetTitle(b) }
			.OrderBy(t => t.DisplayName, Alphabetical.Comparer)
			.ToList();
		return new TitlePair(titles[0], titles[1]);
	}

	public void AppendTo(StringBuilder text)
	{
		foreach (var (title, number) in new[] { (First, 1), (Second, 2) })
		{
			text.AppendLine($"{number}. <b>{Escape(title.DisplayName)}</b>");
			foreach (var line in Describe(title))
				text.AppendLine($"    {Escape(line)}");
		}
	}

	public List<(string Text, ReplyData Data)> DetailsRow() =>
	[
		("First title details", new TitleDetailsData(First.Id)),
		("Second title details", new TitleDetailsData(Second.Id))
	];

	/// <summary>The AniList id, then the source on a line of its own.</summary>
	private static IEnumerable<string> Describe(TitleDto title)
	{
		var id = title.ExternalIds is { AniListId: { } aniListId, State: var state }
			? $"AniList {aniListId} ({state})"
			: "no AniList id";

		return title.MainSourceName is { } source ? [id, source] : [id];
	}
}
