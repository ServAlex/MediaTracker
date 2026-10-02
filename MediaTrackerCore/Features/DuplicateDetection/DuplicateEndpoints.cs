using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.MergeFeature;
using MediaTrackerCore.Features.TitleFeature;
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
        group.MapPost("/{id:guid}/merge", Merge);
        group.MapPost("/{id:guid}/not-duplicate", NotDuplicate);
        group.MapGet("/verdicts", GetVerdicts);
        group.MapDelete("/verdicts/{id:guid}", InvalidateVerdict);
        return group;
    }

    /// <summary>
    /// Proposed pairs in one state (Pending when none is given), the likeliest first. Narrowed to
    /// pairs involving one title, or a title matching a search the way GET /titles matches it.
    /// </summary>
    /// <remarks>The order is total — the bot steps through the list by position.</remarks>
    private static async Task<Ok<List<DuplicateCandidateDto>>> GetCandidates(
        MatchCandidateState? state,
        Guid? titleId,
        string? query,
        CoreContext db,
        CancellationToken ct)
    {
        var wanted = state ?? MatchCandidateState.Pending;
        var candidates = db.TitleMatchCandidates.AsNoTracking().Where(c => c.State == wanted);

        if (titleId is { } id)
            candidates = candidates.Where(c => c.TitleAId == id || c.TitleBId == id);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var matching = db.Titles.Where(TitleSearch.Matching(query)).Select(t => t.Id);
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

    /// <summary>Merges the pair into the title the reviewer chose. 404 once the pair is gone.</summary>
    private static async Task<Results<NoContent, NotFound, BadRequest<string>>> Merge(
        Guid id,
        MergeCandidateDto dto,
        CoreContext db,
        TitleMerger merger,
        CancellationToken ct)
    {
        var candidate = await db.TitleMatchCandidates
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id && c.State == MatchCandidateState.Pending, ct);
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

    /// <summary>
    /// Records that the pair is two titles. Final: later edits and sources never re-propose it;
    /// only invalidating the verdict does.
    /// </summary>
    private static async Task<Results<NoContent, NotFound>> NotDuplicate(
        Guid id,
        NotDuplicateDto dto,
        CoreContext db,
        CancellationToken ct)
    {
        var candidate = await db.TitleMatchCandidates.FirstOrDefaultAsync(c => c.Id == id, ct);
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
                DecidedBy = dto.DecidedBy
            });
        }

        candidate.State = MatchCandidateState.Resolved;
        await db.SaveChangesAsync(ct);

        return TypedResults.NoContent();
    }

    /// <summary>
    /// "Not a duplicate" decisions, newest first, in a total order. Only those whose titles both
    /// still exist: a merge leaves the loser's verdicts behind, copied to the winner.
    /// </summary>
    private static async Task<Ok<List<VerdictDto>>> GetVerdicts(
        Guid? titleId,
        CoreContext db,
        CancellationToken ct)
    {
        var verdicts = db.TitleMatchVerdicts.AsNoTracking().Where(v => v.Verdict == MatchVerdict.NotDuplicate);

        if (titleId is { } id)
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

    /// <summary>
    /// Undoes a verdict given by mistake. Detection runs again for both titles, so the pair is
    /// proposed by the normal route if it still scores.
    /// </summary>
    private static async Task<Results<NoContent, NotFound>> InvalidateVerdict(
        Guid id,
        CoreContext db,
        IBackgroundJobQueue queue,
        CancellationToken ct)
    {
        var verdict = await db.TitleMatchVerdicts.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (verdict is null) return TypedResults.NotFound();

        db.TitleMatchVerdicts.Remove(verdict);
        await db.SaveChangesAsync(ct);

        var titles = await db.Titles
            .Where(t => t.Id == verdict.TitleAId || t.Id == verdict.TitleBId)
            .Select(t => t.Id)
            .ToListAsync(ct);
        foreach (var titleId in titles)
            await queue.EnqueueAsync(BackgroundJobKind.DetectDuplicates, titleId, ct);

        return TypedResults.NoContent();
    }
}
