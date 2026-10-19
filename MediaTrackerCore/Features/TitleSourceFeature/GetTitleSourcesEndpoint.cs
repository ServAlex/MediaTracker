using FastEndpoints;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleSourceFeature;

public sealed record GetTitleSourcesRequest
{
	public Guid TitleId { get; init; }
}

public sealed class GetTitleSourcesEndpoint(CoreContext db, TitleSourceMapper mapper)
	: Endpoint<GetTitleSourcesRequest, Ok<List<TitleSourceDto>>>
{
	public override void Configure()
	{
		Get("/titles/{titleId:guid}/sources");
		Description(d => d.WithTags(TitleSourcesGroup.Tag));
	}

	public override async Task<Ok<List<TitleSourceDto>>> ExecuteAsync(GetTitleSourcesRequest req, CancellationToken ct)
	{
		var sources = await db.TitleSources
			.AsNoTracking()
			.Where(s => s.TitleId == req.TitleId)
			.ToListAsync(ct);

		return TypedResults.Ok(sources.Select(mapper.ToDto).ToList());
	}
}
