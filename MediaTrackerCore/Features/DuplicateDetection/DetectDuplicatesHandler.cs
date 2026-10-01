using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DuplicateDetection;

/// <summary>
/// Scores one title against every other and keeps a <see cref="TitleMatchCandidate"/> for each
/// pair worth a look. Idempotent: a re-run rewrites the same rows.
/// </summary>
/// <remarks>
/// All-pairs on purpose — at a few thousand titles it is milliseconds, and blocking keys would
/// quietly lose recall. A pair with a verdict is never re-proposed, and a decided candidate is
/// left as it was decided.
/// </remarks>
public sealed class DetectDuplicatesHandler(
    CoreContext context,
    ILogger<DetectDuplicatesHandler> logger) : IBackgroundJobHandler
{
    public async Task HandleAsync(BackgroundJob job, CancellationToken cancellationToken)
    {
        if (job.TargetId is not { } titleId)
        {
            logger.LogWarning("DetectDuplicates job {JobId} has no target title.", job.Id);
            return;
        }

        var titles = await context.Titles
            .AsNoTracking()
            .Include(t => t.Sources)
            .ToListAsync(cancellationToken);

        if (titles.FirstOrDefault(t => t.Id == titleId) is not { } target)
        {
            // Merged away or deleted since the job was queued; its candidates went with it.
            logger.LogInformation("Title {TitleId} no longer exists; nothing to detect.", titleId);
            return;
        }

        var decided = (await context.TitleMatchVerdicts
                .Where(v => v.TitleAId == titleId || v.TitleBId == titleId)
                .Select(v => new { v.TitleAId, v.TitleBId })
                .ToListAsync(cancellationToken))
            .Select(v => (v.TitleAId, v.TitleBId))
            .ToHashSet();

        var existing = await context.TitleMatchCandidates
            .Where(c => c.TitleAId == titleId || c.TitleBId == titleId)
            .ToDictionaryAsync(c => (c.TitleAId, c.TitleBId), cancellationToken);

        var subject = MatchSubject.From(target);
        var now = DateTime.UtcNow;
        int written = 0, removed = 0;

        foreach (var other in titles.Where(t => t.Id != titleId))
        {
            var pair = PairOrder.Of(titleId, other.Id);
            if (decided.Contains(pair)) continue;

            var score = DuplicateScorer.Score(subject, MatchSubject.From(other));
            existing.TryGetValue(pair, out var candidate);

            // Only pending proposals move; one already reviewed stays as it was reviewed.
            if (candidate is not null && candidate.State != MatchCandidateState.Pending) continue;

            if (score.Tier == MatchTier.Discarded)
            {
                if (candidate is null) continue;
                context.TitleMatchCandidates.Remove(candidate);
                removed++;
                continue;
            }

            if (candidate is null)
            {
                candidate = new TitleMatchCandidate { Id = Guid.NewGuid(), TitleAId = pair.A, TitleBId = pair.B };
                context.TitleMatchCandidates.Add(candidate);
            }

            candidate.Score = score.Score;
            candidate.Tier = score.Tier;
            candidate.Evidence = score.Evidence;
            candidate.DetectedAt = now;
            written++;
        }

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Detected duplicates for title {TitleId}: {Written} candidate(s) kept, {Removed} dropped below the floor.",
            titleId, written, removed);
    }
}
