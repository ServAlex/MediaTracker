using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.TitleFeature;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.MergeFeature;

public sealed record UndoMergeRequest
{
	public Guid Id { get; init; }

	[FromBody] public required UndoMergeDto Body { get; init; }
}

/// <summary>Takes the merged title back out; returns it as restored.</summary>
/// <remarks>
/// 409 once it is undone, or when it cannot be: the title it went into was merged on or deleted,
/// or none of its sources are left there.
/// </remarks>
public sealed class UndoMergeEndpoint(TitleMergeUndoer undoer, CoreContext db, TitleMapper mapper)
	: Endpoint<UndoMergeRequest, Results<Ok<TitleDto>, NotFound, Conflict>>
{
	public override void Configure()
	{
		Post("/merges/{id:guid}/undo");
		Description(d => d.WithTags("Merge"));
	}

	public override async Task<Results<Ok<TitleDto>, NotFound, Conflict>> ExecuteAsync(UndoMergeRequest req, CancellationToken ct)
	{
		if (!await db.TitleMergeRecords.AnyAsync(r => r.Id == req.Id, ct)) return TypedResults.NotFound();
		if (await undoer.UndoAsync(req.Id, req.Body.UndoneBy, ct) is not { } restoredId) return TypedResults.Conflict();

		var restored = await db.Titles
			.AsNoTracking()
			.Include(t => t.Sources)
			.FirstAsync(t => t.Id == restoredId, ct);
		return TypedResults.Ok(mapper.ToDtoWithSources(restored));
	}
}
