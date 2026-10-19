using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Infrastructure.Matching;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.ExternalIdFeature;

public sealed record SearchAniListRequest
{
	[QueryParam(IsRequired = true)] public string Query { get; init; } = "";
}

/// <summary>
/// AniList searched by hand, for someone picking the entry to add a title for: the entries closest
/// to the query by name, best first, each with the title tracking it.
/// </summary>
public sealed class SearchAniListEndpoint(IAniListClient aniList, CoreContext db)
	: Endpoint<SearchAniListRequest, Ok<List<AniListEntryDto>>>
{
	private const int Shown = 5;

	// A name the query begins is likelier what was meant than one merely spelled close to it.
	private const double PrefixBonus = 0.5;

	public override void Configure()
	{
		Get("/anilist/search");
		Description(d => d.WithTags("AniList"));
	}

	public override async Task<Ok<List<AniListEntryDto>>> ExecuteAsync(SearchAniListRequest req, CancellationToken ct)
	{
		var query = req.Query;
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
