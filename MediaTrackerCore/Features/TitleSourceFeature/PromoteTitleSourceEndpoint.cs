using FastEndpoints;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleSourceFeature;

public sealed record PromoteTitleSourceRequest
{
	public Guid SourceId { get; init; }
}

public sealed class PromoteTitleSourceEndpoint(CoreContext db, TitleSourceMapper mapper)
	: Endpoint<PromoteTitleSourceRequest, Results<Ok<TitleSourceDto>, NotFound>>
{
	public override void Configure()
	{
		Post("{sourceId:guid}/promote");
		Group<TitleSourcesGroup>();
	}

	public override async Task<Results<Ok<TitleSourceDto>, NotFound>> ExecuteAsync(PromoteTitleSourceRequest req, CancellationToken ct)
	{
		var entity = await db.TitleSources.FirstOrDefaultAsync(s => s.Id == req.SourceId, ct);
		if (entity is null) return TypedResults.NotFound();

		if (entity.IsPrimary) return TypedResults.Ok(mapper.ToDto(entity));

		await db.TitleSources
			.Where(s => s.TitleId == entity.TitleId && s.Id != req.SourceId)
			.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsPrimary, false), ct);

		entity.IsPrimary = true;
		await db.SaveChangesAsync(ct);

		return TypedResults.Ok(mapper.ToDto(entity));
	}
}
