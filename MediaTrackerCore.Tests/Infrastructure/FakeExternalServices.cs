using MediaTrackerCore.Features.ExternalIdFeature;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Features.ExternalIdFeature.ArmServer;

namespace MediaTrackerCore.Tests.Infrastructure;

/// <summary>AniList as a dictionary: nothing in the tests may reach the real service.</summary>
public sealed class FakeAniList : IAniListClient
{
	public Dictionary<int, AniListMedia> Entries { get; } = [];

	public List<string> Searches { get; } = [];

	/// <summary>What a search answers, in AniList's order, where the name match below is too strict.</summary>
	public Dictionary<string, List<int>> SearchResults { get; } = [];

	/// <summary>Entries whose romaji or English title is the search, ignoring case.</summary>
	public Task<IReadOnlyList<AniListMedia>> SearchAsync(string search, CancellationToken cancellationToken = default)
	{
		Searches.Add(search);
		if (SearchResults.TryGetValue(search, out var ids))
			return Task.FromResult<IReadOnlyList<AniListMedia>>([.. ids.Select(id => Entries[id])]);

		return Task.FromResult<IReadOnlyList<AniListMedia>>([
			.. Entries.Values.Where(e =>
				string.Equals(e.Title?.Romaji, search, StringComparison.OrdinalIgnoreCase) ||
				string.Equals(e.Title?.English, search, StringComparison.OrdinalIgnoreCase))
		]);
	}

	public Task<AniListMedia?> GetWithRelationsAsync(int id, CancellationToken cancellationToken = default) =>
		Task.FromResult(Entries.GetValueOrDefault(id));

	public Task<SequelDepth?> GetSequelDepthAsync(int id, int? countCap = null, CancellationToken cancellationToken = default) =>
		Task.FromResult<SequelDepth?>(Entries.ContainsKey(id) ? new SequelDepth(1, IsExact: true) : null);
}

/// <summary>arm-server as a dictionary; null for an id it has no mapping for, as the real one answers.</summary>
public sealed class FakeArmServer : IArmServerApi
{
	public Dictionary<int, ArmIds> Mappings { get; } = [];

	public Task<ArmIds?> GetIdsAsync(string source, int id, CancellationToken cancellationToken = default) =>
		Task.FromResult(Mappings.GetValueOrDefault(id));
}
