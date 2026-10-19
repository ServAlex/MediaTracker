using MediaTrackerContracts.Titles;

namespace MediaTrackerCore.Features.ExternalIdFeature.ArmServer;

public static class ArmServerApiExtensions
{
	// AniDB and MAL ids reach AniList through arm-server, as cross-mapping does the other way.
	public static async Task<int?> AniListIdOfAsync(this IArmServerApi armServer, ExternalIdSource source, int id, CancellationToken ct) =>
		source switch
		{
			ExternalIdSource.AniList => id,
			ExternalIdSource.MyAnimeList => (await armServer.GetIdsAsync("myanimelist", id, ct))?.AniList,
			_ => (await armServer.GetIdsAsync("anidb", id, ct))?.AniList
		};
}
