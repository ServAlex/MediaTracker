using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.Infrastructure.Matching;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

/// <remarks>
/// Names are read from the query as sent: bound to a property, a value is split at its commas, and
/// a name with a comma found nothing.
/// </remarks>
public sealed record FindSameReleaseRequest
{
	[QueryParam(IsRequired = true)] public int Season { get; init; }
}

/// <summary>
/// Titles a forwarded release already belongs to: one of its names on the title after
/// normalization, and the same season. Coarse — differently translated names do not meet here.
/// </summary>
public sealed class FindSameReleaseEndpoint(CoreContext db, TitleMapper mapper) : Endpoint<FindSameReleaseRequest, Ok<List<TitleDto>>>
{
	public override void Configure()
	{
		Get("same-release");
		Group<TitlesGroup>();
	}

	public override async Task<Ok<List<TitleDto>>> ExecuteAsync(FindSameReleaseRequest req, CancellationToken ct)
	{
		var wanted = HttpContext.Request.Query["names"]
			.Select(n => NameNormalizer.NormalizeCompact(n!))
			.Where(n => n.Length > 0)
			.ToHashSet();

		// In memory: normalization cannot run in SQL, and the whole table is small.
		var titles = await db.Titles
			.AsNoTracking()
			.Include(t => t.Sources)
			.ToListAsync(ct);

		return TypedResults.Ok(titles
			.Where(t => t.AggregatedNames.Any(n => wanted.Contains(NameNormalizer.NormalizeCompact(n))))
			// Names never carry a season, so a sequel shares its names with the first season.
			.Where(t => t.Sources.Select(s => s.ParsedSeason).DefaultIfEmpty(1).Max() == req.Season)
			.Select(mapper.ToDtoWithSources)
			.ToList());
	}
}
