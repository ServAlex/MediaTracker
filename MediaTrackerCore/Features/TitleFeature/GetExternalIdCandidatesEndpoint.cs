using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record GetExternalIdCandidatesRequest
{
	public Guid Id { get; init; }
}

/// <summary>What the last resolution considered, best first; the five a human would choose among.</summary>
public sealed class GetExternalIdCandidatesEndpoint(CoreContext db)
	: Endpoint<GetExternalIdCandidatesRequest, Results<Ok<List<ExternalIdCandidateDto>>, NotFound>>
{
	public override void Configure()
	{
		Get("{id:guid}/external-id-candidates");
		Group<TitlesGroup>();
	}

	public override async Task<Results<Ok<List<ExternalIdCandidateDto>>, NotFound>> ExecuteAsync(
		GetExternalIdCandidatesRequest req, CancellationToken ct)
	{
		var title = await db.Titles.AsNoTracking().FirstOrDefaultAsync(t => t.Id == req.Id, ct);
		if (title is null) return TypedResults.NotFound();

		return TypedResults.Ok(title.ResolutionCandidates
			.OrderByDescending(c => c.Score)
			.Take(5)
			.Select(c => new ExternalIdCandidateDto(
				c.AniListId, c.RomajiTitle ?? c.EnglishTitle ?? $"AniList {c.AniListId}", c.SeasonYear, c.Score))
			.ToList());
	}
}
