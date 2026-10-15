using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Infrastructure.Matching;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.ExternalIdFeature;

/// <summary>AniList searched by hand, for someone picking the entry to add a title for.</summary>
public static class AniListSearchEndpoints
{
	private const int Shown = 5;

	// A name the query begins is likelier what was meant than one merely spelled close to it.
	private const double PrefixBonus = 0.5;

	public static RouteGroupBuilder MapAniListSearchEndpoints(this RouteGroupBuilder group)
	{
		group.MapGet("/search", Search);
		return group;
	}

	/// <summary>The entries closest to the query by name, best first, each with the title tracking it.</summary>
	private static async Task<Ok<List<AniListEntryDto>>> Search(
		string query,
		IAniListClient aniList,
		CoreContext db,
		CancellationToken ct)
	{
		var found = await aniList.SearchAsync(query, ct);

		// Stable, so AniList's own order settles a tie.
		var best = found.OrderByDescending(media => Score(query, media)).Take(Shown).ToList();

		var ids = best.Select(media => (int?)media.Id).ToList();
		var holders = await db.Titles
			.Where(t => t.ExternalIds.State == ResolutionState.Approved && ids.Contains(t.ExternalIds.AniListId))
			.Select(t => new { AniListId = t.ExternalIds.AniListId!.Value, t.Id })
			.ToListAsync(ct);
		var holderOf = holders.DistinctBy(h => h.AniListId).ToDictionary(h => h.AniListId, h => h.Id);

		return TypedResults.Ok(best
			.Select(media => new AniListEntryDto(
				media.Id,
				media.Title?.Romaji ?? media.Title?.English ?? $"AniList {media.Id}",
				media.SeasonYear ?? media.StartDate?.Year,
				media.Format,
				holderOf.TryGetValue(media.Id, out var holder) ? holder : null))
			.ToList());
	}

	private static double Score(string query, AniListMedia media) =>
		media.AllTitles().Select(name => Score(query, name)).DefaultIfEmpty(0).Max();

	private static double Score(string query, string name) =>
		NameSimilarity.CompareAnyLength(query, name)
		+ (NameNormalizer.NormalizeCompact(name).StartsWith(NameNormalizer.NormalizeCompact(query), StringComparison.Ordinal)
			? PrefixBonus
			: 0);
}
