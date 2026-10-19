using FastEndpoints;
using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DuplicateDetection;

public sealed record MarkNotDuplicateRequest
{
	public Guid Id { get; init; }

	[FromBody] public required NotDuplicateDto Body { get; init; }
}

/// <summary>
/// Records that the pair is two titles. Final: later edits and sources never re-propose it;
/// only invalidating the verdict does.
/// </summary>
public sealed class MarkNotDuplicateEndpoint(CoreContext db) : Endpoint<MarkNotDuplicateRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Post("{id:guid}/not-duplicate");
		Group<DuplicatesGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(MarkNotDuplicateRequest req, CancellationToken ct)
	{
		var candidate = await db.TitleMatchCandidates.FirstOrDefaultAsync(c => c.Id == req.Id, ct);
		if (candidate is null) return TypedResults.NotFound();

		// Deciding twice is the same as deciding once.
		if (candidate.State != MatchCandidateState.Pending) return TypedResults.NoContent();

		var decided = await db.TitleMatchVerdicts
			.AnyAsync(v => v.TitleAId == candidate.TitleAId && v.TitleBId == candidate.TitleBId, ct);
		if (!decided)
		{
			db.TitleMatchVerdicts.Add(new TitleMatchVerdict
			{
				Id = Guid.NewGuid(),
				TitleAId = candidate.TitleAId,
				TitleBId = candidate.TitleBId,
				Verdict = MatchVerdict.NotDuplicate,
				ScoreAtDecision = candidate.Score,
				DecidedAt = DateTime.UtcNow,
				DecidedBy = req.Body.DecidedBy
			});
		}

		candidate.State = MatchCandidateState.Resolved;
		await db.SaveChangesAsync(ct);

		return TypedResults.NoContent();
	}
}
