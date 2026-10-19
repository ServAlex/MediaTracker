using FastEndpoints;
using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.TitleFeature;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DuplicateDetection;

public sealed record GetDuplicateCandidatesRequest
{
	[QueryParam] public MatchCandidateState? State { get; init; }

	[QueryParam] public Guid? TitleId { get; init; }

	[QueryParam] public string? Query { get; init; }
}

/// <summary>
/// Proposed pairs in one state (Pending when none is given), the likeliest first. Narrowed to
/// pairs involving one title, or a title matching a search the way GET /titles matches it.
/// </summary>
/// <remarks>The order is total — the bot steps through the list by position.</remarks>
public sealed class GetDuplicateCandidatesEndpoint(CoreContext db)
	: Endpoint<GetDuplicateCandidatesRequest, Ok<List<DuplicateCandidateDto>>>
{
	public override void Configure()
	{
		Get("/");
		Group<DuplicatesGroup>();
	}

	public override async Task<Ok<List<DuplicateCandidateDto>>> ExecuteAsync(GetDuplicateCandidatesRequest req, CancellationToken ct)
	{
		var wanted = req.State ?? MatchCandidateState.Pending;
		var candidates = db.TitleMatchCandidates.AsNoTracking().Where(c => c.State == wanted);

		if (req.TitleId is { } id)
			candidates = candidates.Where(c => c.TitleAId == id || c.TitleBId == id);

		if (!string.IsNullOrWhiteSpace(req.Query))
		{
			var matching = db.Titles.Where(TitleSearch.Matching(req.Query)).Select(t => t.Id);
			candidates = candidates.Where(c => matching.Contains(c.TitleAId) || matching.Contains(c.TitleBId));
		}

		var listed = await candidates
			.OrderByDescending(c => c.Score)
			.ThenBy(c => c.DetectedAt)
			.ThenBy(c => c.Id)
			.Select(c => new DuplicateCandidateDto(
				c.Id,
				new TitleRefDto(c.TitleAId, c.TitleA!.Name),
				new TitleRefDto(c.TitleBId, c.TitleB!.Name),
				c.Score,
				c.Tier,
				c.State,
				c.Evidence.Select(e => new MatchEvidenceDto(e.Code, e.Detail, e.Weight)).ToList(),
				c.DetectedAt))
			.ToListAsync(ct);

		return TypedResults.Ok(listed);
	}
}
