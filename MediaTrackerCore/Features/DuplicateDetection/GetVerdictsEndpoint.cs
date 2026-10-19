using FastEndpoints;
using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DuplicateDetection;

public sealed record GetVerdictsRequest
{
	[QueryParam] public Guid? TitleId { get; init; }
}

/// <summary>
/// "Not a duplicate" decisions, newest first, in a total order. Only those whose titles both
/// still exist: a merge leaves the loser's verdicts behind, copied to the winner.
/// </summary>
public sealed class GetVerdictsEndpoint(CoreContext db) : Endpoint<GetVerdictsRequest, Ok<List<VerdictDto>>>
{
	public override void Configure()
	{
		Get("verdicts");
		Group<DuplicatesGroup>();
	}

	public override async Task<Ok<List<VerdictDto>>> ExecuteAsync(GetVerdictsRequest req, CancellationToken ct)
	{
		var verdicts = db.TitleMatchVerdicts.AsNoTracking().Where(v => v.Verdict == MatchVerdict.NotDuplicate);

		if (req.TitleId is { } id)
			verdicts = verdicts.Where(v => v.TitleAId == id || v.TitleBId == id);

		var listed = await (
				from v in verdicts
				join a in db.Titles on v.TitleAId equals a.Id
				join b in db.Titles on v.TitleBId equals b.Id
				orderby v.DecidedAt descending, v.Id
				select new VerdictDto(
					v.Id,
					new TitleRefDto(a.Id, a.Name),
					new TitleRefDto(b.Id, b.Name),
					v.ScoreAtDecision,
					v.DecidedAt,
					v.DecidedBy))
			.ToListAsync(ct);

		return TypedResults.Ok(listed);
	}
}
