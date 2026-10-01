using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DuplicateDetection;

public static class DuplicateEndpoints
{
    public static RouteGroupBuilder MapDuplicateEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetCandidates);
        return group;
    }

    /// <summary>Proposed pairs in one state, the likeliest first. Pending when no state is given.</summary>
    private static async Task<Ok<List<DuplicateCandidateDto>>> GetCandidates(
        MatchCandidateState? state,
        CoreContext db,
        CancellationToken ct)
    {
        var wanted = state ?? MatchCandidateState.Pending;

        var candidates = await db.TitleMatchCandidates
            .AsNoTracking()
            .Where(c => c.State == wanted)
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.DetectedAt)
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

        return TypedResults.Ok(candidates);
    }
}
