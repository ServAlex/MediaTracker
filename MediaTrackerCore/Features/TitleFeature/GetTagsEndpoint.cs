using FastEndpoints;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record GetTagsRequest
{
	[QueryParam] public string? Query { get; init; }
}

/// <summary>Curated tags first, then the ones release teams used, each containing the query.</summary>
public sealed class GetTagsEndpoint(CoreContext db) : Endpoint<GetTagsRequest, Ok<List<string>>>
{
	public override void Configure()
	{
		Get("tags");
		Group<TitlesGroup>();
	}

	public override async Task<Ok<List<string>>> ExecuteAsync(GetTagsRequest req, CancellationToken ct)
	{
		var curated = await db.Titles.SelectMany(t => t.Tags).Distinct().ToListAsync(ct);
		var fromSources = await db.TitleSources.SelectMany(s => s.Tags).Distinct().ToListAsync(ct);

		var tags = curated.Order(StringComparer.OrdinalIgnoreCase)
			.Concat(fromSources.Order(StringComparer.OrdinalIgnoreCase))
			.Where(tag => string.IsNullOrEmpty(req.Query) || tag.Contains(req.Query, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList();

		return TypedResults.Ok(tags);
	}
}
