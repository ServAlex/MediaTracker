using MediaTrackerContracts.Titles;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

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

	private static string? Link(string prefix, int? id) => id is null ? null : prefix + id;
}
