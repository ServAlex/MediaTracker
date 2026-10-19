using FastEndpoints;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleSourceFeature;

public sealed record GetTitleSourceRequest
{
	public Guid SourceId { get; init; }
}

public sealed class GetTitleSourceEndpoint(CoreContext db, TitleSourceMapper mapper)
	: Endpoint<GetTitleSourceRequest, Results<Ok<TitleSourceDto>, NotFound>>
{
	public override void Configure()
	{
		Get("{sourceId:guid}");
		Group<TitleSourcesGroup>();
	}

	public override async Task<Results<Ok<TitleSourceDto>, NotFound>> ExecuteAsync(GetTitleSourceRequest req, CancellationToken ct)
	{
		var source = await db.TitleSources
			.AsNoTracking()
			.FirstOrDefaultAsync(s => s.Id == req.SourceId, ct);

		return source is null
			? TypedResults.NotFound()
			: TypedResults.Ok(mapper.ToDto(source) with { PostText = source.PostText });
	}
}
