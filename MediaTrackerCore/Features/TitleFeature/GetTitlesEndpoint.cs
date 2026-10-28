using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record GetTitlesRequest
{
	[QueryParam] public string? Query { get; init; }

	[QueryParam] public TitleStatus? Status { get; init; }

	[QueryParam] public ResolutionState? ExternalIdState { get; init; }

	[QueryParam] public int? MinSources { get; init; }
}

public sealed class GetTitlesEndpoint(CoreContext db, TitleMapper mapper) : Endpoint<GetTitlesRequest, Ok<List<TitleDto>>>
{
	public override void Configure()
	{
		Get("/");
		Group<TitlesGroup>();
	}

	public override async Task<Ok<List<TitleDto>>> ExecuteAsync(GetTitlesRequest req, CancellationToken ct)
	{
		var titlesQuery = db.Titles
			.AsNoTracking()
			.Include(t => t.Sources)
			.AsQueryable();

		if (req.Status is not null)
		{
			titlesQuery = titlesQuery.Where(t => t.Status == req.Status);
		}

		if (req.ExternalIdState is not null)
		{
			titlesQuery = titlesQuery.Where(t => t.ExternalIds.State == req.ExternalIdState);
		}

		if (req.MinSources is { } minSources)
		{
			titlesQuery = titlesQuery.Where(t => t.Sources.Count >= minSources);
		}

		if (!string.IsNullOrWhiteSpace(req.Query))
		{
			titlesQuery = titlesQuery.Where(TitleSearch.Matching(req.Query));
		}

		var titles = await titlesQuery.ToListAsync(ct);
		return TypedResults.Ok(titles.Select(mapper.ToDtoWithSources).ToList());
	}
}
