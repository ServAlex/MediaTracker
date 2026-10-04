using System.Text.RegularExpressions;
using MediaTrackerContracts.Titles;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>The database and id in an AniList, MyAnimeList or AniDB anime link.</summary>
public static partial class ExternalIdLinkParser
{
	public static (ExternalIdSource Source, int Id)? Parse(string? text)
	{
		if (string.IsNullOrWhiteSpace(text)) return null;

		foreach (var (source, link) in new[]
		         {
			         (ExternalIdSource.AniList, AniList()),
			         (ExternalIdSource.MyAnimeList, MyAnimeList()),
			         (ExternalIdSource.AniDb, AniDb())
		         })
		{
			if (link.Match(text) is { Success: true } match && int.TryParse(match.Groups["id"].Value, out var id) && id > 0)
				return (source, id);
		}

		return null;
	}

	[GeneratedRegex(@"anilist\.co/anime/(?<id>\d+)", RegexOptions.IgnoreCase)]
	private static partial Regex AniList();

	[GeneratedRegex(@"myanimelist\.net/anime/(?<id>\d+)", RegexOptions.IgnoreCase)]
	private static partial Regex MyAnimeList();

	// anidb.net/anime/123, the short anidb.net/a123, and the old animedb.pl?show=anime&aid=123
	[GeneratedRegex(@"anidb\.net/(?:anime/|a(?=\d)|perl-bin/animedb\.pl\?\S*?\baid=)(?<id>\d+)", RegexOptions.IgnoreCase)]
	private static partial Regex AniDb();
}
