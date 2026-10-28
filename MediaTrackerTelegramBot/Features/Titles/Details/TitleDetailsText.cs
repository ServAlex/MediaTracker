using System.Text;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using Telegram.Bot.Types;
using MediaTrackerTelegramBot.Features.ExternalIds;
using MediaTrackerTelegramBot.Messaging;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Titles.Details;

/// <summary>
/// The details message body. Shared, because approving ids rewrites the same message the
/// details view sent.
/// </summary>
public static class TitleDetailsText
{
	public static string Render(TitleDto title, List<TitleSourceDto> sources)
	{
		var primarySource = sources.FirstOrDefault(s => s.IsPrimary);
		var unconfirmed = title.ExternalIds.State == ResolutionState.Provisional;
		string FromAniList(string html) => unconfirmed ? $"<i>{html}</i>" : html;

		var sb = new StringBuilder();
		sb.AppendLine($"<b>{Escape(title.DisplayName)}</b>");
		sb.AppendLine($"status: <b>{title.Status}</b>");
		if (title.AiringYear is { } year)
		{
			var season = title.AiringSeason is { } airing ? $"{airing.ToString().ToLowerInvariant()} " : "";
			sb.AppendLine($"airing season: <b>{FromAniList($"{season}{year}")}</b>");
		}
		if (title.AiringStartDate is { } start)
			sb.AppendLine($"airing start: <b>{FromAniList($"{start:yyyy-MM-dd}")}</b>");
		if (title.Tags.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("tags:");
			sb.AppendLine(Escape(string.Join(", ", title.Tags.Sorted())));
		}

		if (title.AggregatedNames.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("alternative names:");
			var ours = title.AlternativeNames.Concat(sources.SelectMany(s => s.Names)).ToHashSet(StringComparer.OrdinalIgnoreCase);
			sb.AppendLine(string.Join("\n", title.AggregatedNames.Sorted().Select(name =>
				ours.Contains(name) || !title.ExternalNames.Contains(name, StringComparer.OrdinalIgnoreCase)
					? Escape(name)
					: FromAniList(Escape(name)))));
		}

		if (title.ExternalLinks.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("external links:");
			sb.AppendLine(Escape(string.Join("\n", title.ExternalLinks)));
		}

		sb.AppendLine();
		sb.AppendLine($"external databases ({title.ExternalIds.State}):");
		foreach (var link in ExternalIdLinks.For(title.ExternalIds))
			sb.AppendLine(FromAniList(Escape(link)));
		if (LookupOf(title.ExternalIds) is { } lookup)
			sb.AppendLine(Escape(lookup));

		if (primarySource is not null)
		{
			sb.AppendLine();
			sb.AppendLine($"main source: {Unlinked(primarySource.ReleaserName)}");
			sb.AppendLine(Escape(primarySource.Link));
			if (primarySource.Tags.Count > 0)
			{
				sb.AppendLine();
				sb.AppendLine(Escape(string.Join(", ", primarySource.Tags.Sorted())));
			}
		}

		// Each linked to its post, to compare what was joined with the main source.
		var others = sources.Where(s => !s.IsPrimary).Select(s => $"<a href=\"{Escape(s.Link)}\">{Escape(s.ReleaserName)}</a>").ToList();
		if (others.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine(others.Count == 1 ? $"other sources: {others[0]}" : $"other sources:\n{string.Join("\n", others)}");
		}

		return sb.ToString();
	}

	/// <summary>
	/// How the AniList lookup went, where the ids alone do not say: "searched, nothing found" and
	/// "not searched yet" otherwise look the same.
	/// </summary>
	private static string? LookupOf(ExternalIdsDto ids)
	{
		var error = ids.Lookup?.Error?.Split('\n')[0];

		return (ids.Lookup?.State, ids.State) switch
		{
			// a queued job with an error is waiting out a retry
			(ExternalIdLookupState.Queued, _) when error is not null => $"AniList lookup failed, will retry: {error}",
			(ExternalIdLookupState.Queued, _) => "AniList lookup queued",
			(ExternalIdLookupState.Running, _) => "AniList lookup running",
			(ExternalIdLookupState.Failed, _) => $"AniList lookup failed: {error}",
			(_, ResolutionState.NoMatch) when ids.Candidates == 0 => "searched AniList: nothing found",
			(_, ResolutionState.NoMatch) when ids.Tied => $"searched AniList: {ids.Candidates} candidates, the best tied at {ids.BestScore} %",
			(_, ResolutionState.NoMatch) =>
				$"searched AniList: {ids.Candidates} candidates, none close enough (best {ids.BestScore} %)",
			(_, ResolutionState.Unresolved) => "not looked up on AniList yet",
			_ => null
		};
	}

	/// <summary>
	/// On, with the link left to Telegram. Naming one made Telegram fetch it before answering,
	/// and a post it could not preview held the send for 7 s and then refused it with 429.
	/// </summary>
	public static readonly LinkPreviewOptions Preview = new() { IsDisabled = false };
}
