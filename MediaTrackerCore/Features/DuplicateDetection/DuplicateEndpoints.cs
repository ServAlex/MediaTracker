using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DuplicateDetection;

public static class DuplicateEndpoints
{
    public static RouteGroupBuilder MapDuplicateEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetCandidates);
        group.MapPost("/sweep", Sweep);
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

    /// <summary>
    /// Detection for every title, for when it has not run or the scorer changed. A title that
    /// already has a job waiting keeps that one.
    /// </summary>
    private static async Task<Ok<SweepResultDto>> Sweep(
        CoreContext db,
        IBackgroundJobQueue queue,
        CancellationToken ct)
    {
        var titleIds = await db.Titles.Select(t => t.Id).ToListAsync(ct);

        var queued = 0;
        foreach (var titleId in titleIds)
            if (await queue.EnqueueAsync(BackgroundJobKind.DetectDuplicates, titleId, ct) is not null)
                queued++;

        return TypedResults.Ok(new SweepResultDto(titleIds.Count, queued));
    }
}
