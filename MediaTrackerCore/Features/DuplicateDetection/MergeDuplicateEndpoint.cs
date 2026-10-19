using FastEndpoints;
using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.MergeFeature;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DuplicateDetection;

public sealed record MergeDuplicateRequest
{
	public Guid Id { get; init; }

	[FromBody] public required MergeCandidateDto Body { get; init; }
}

/// <summary>Merges the pair into the title the reviewer chose. 404 once the pair is gone.</summary>
public sealed class MergeDuplicateEndpoint(CoreContext db, TitleMerger merger)
	: Endpoint<MergeDuplicateRequest, Results<NoContent, NotFound, BadRequest<string>>>
{
	public override void Configure()
	{
		Post("{id:guid}/merge");
		Group<DuplicatesGroup>();
	}

	public override async Task<Results<NoContent, NotFound, BadRequest<string>>> ExecuteAsync(MergeDuplicateRequest req, CancellationToken ct)
	{
		var dto = req.Body;
		var candidate = await db.TitleMatchCandidates
			.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == req.Id && c.State == MatchCandidateState.Pending, ct);
		if (candidate is null) return TypedResults.NotFound();

		Guid loserId;
		if (dto.WinnerId == candidate.TitleAId) loserId = candidate.TitleBId;
		else if (dto.WinnerId == candidate.TitleBId) loserId = candidate.TitleAId;
		else return TypedResults.BadRequest("The winner must be one of the pair.");

		// The candidate goes with the loser, deleted by its foreign key.
		return await merger.MergeAsync(loserId, dto.WinnerId, dto.MergedBy, candidate.Score, ct) == MergeOutcome.Merged
			? TypedResults.NoContent()
			: TypedResults.NotFound();
	}
}
