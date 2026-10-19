using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.TitleFeature;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.MergeFeature;

public sealed record MergeTitleRequest
{
	public Guid Id { get; init; }

	public Guid TargetId { get; init; }

	[FromBody] public required MergeTitlesDto Body { get; init; }
}

public sealed class MergeTitleEndpoint(TitleMerger merger, CoreContext db, TitleMapper mapper)
	: Endpoint<MergeTitleRequest, Results<Ok<TitleDto>, NotFound, BadRequest<string>>>
{
	public override void Configure()
	{
		Post("/titles/{id:guid}/merge-into/{targetId:guid}");
		Description(d => d.WithTags("Merge"));
	}

	public override async Task<Results<Ok<TitleDto>, NotFound, BadRequest<string>>> ExecuteAsync(MergeTitleRequest req, CancellationToken ct)
	{
		switch (await merger.MergeAsync(req.Id, req.TargetId, req.Body.MergedBy, null, ct))
		{
			case MergeOutcome.SameTitle:
				return TypedResults.BadRequest("A title cannot be merged into itself.");
			case MergeOutcome.NotFound:
				return TypedResults.NotFound();
		}

		var winner = await db.Titles
			.AsNoTracking()
			.Include(t => t.Sources)
			.FirstAsync(t => t.Id == req.TargetId, ct);

		return TypedResults.Ok(mapper.ToDtoWithSources(winner));
	}
}
