using MediaTrackerContracts.Titles;

namespace MediaTrackerTelegramBot.Features.ExternalIds;

/// <summary>
/// The pages a resolved title can be looked up on. Core stores ids; the link shape is a
/// display concern and lives here.
/// </summary>
public static class ExternalIdLinks
{
	public static List<string> For(ExternalIdsDto ids) =>
	[
		.. new[]
		{
			Link("https://anilist.co/anime/", ids.AniListId),
			Link("https://myanimelist.net/anime/", ids.MalId),
			Link("https://anidb.net/anime/", ids.AniDbId)
		}.OfType<string>()
	];

	public static string AniList(int id) => Link("https://anilist.co/anime/", id)!;

	public static string AniListSearch(string? query = null) =>
		"https://anilist.co/search/anime" + (string.IsNullOrEmpty(query) ? "" : $"?search={Uri.EscapeDataString(query)}");

	public static string AniDbSearch(string? query = null) =>
		"https://anidb.net/anime/" + (string.IsNullOrEmpty(query) ? "" : $"?adb.search={Uri.EscapeDataString(query)}&do.search=1");

	public static string MyAnimeListSearch(string? query = null) =>
		"https://myanimelist.net/anime.php" + (string.IsNullOrEmpty(query) ? "" : $"?q={Uri.EscapeDataString(query)}&cat=anime");

	private static string? Link(string prefix, int? id) => id is null ? null : prefix + id;
}
