using System.Text.Json;
using MediaTrackerContracts.Duplicates;
using MediaTrackerContracts.Notifications;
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
/// A pair reaching <see cref="MatchTier.Strong"/> — new, or lifted from a lower tier — raises a
/// notification; a re-run that leaves it there does not raise another.
/// <para>
/// All-pairs on purpose — at a few thousand titles it is milliseconds, and blocking keys would
/// quietly lose recall. A pair with a verdict is never re-proposed; a reviewed candidate whose
/// verdict has been invalidated is proposed again.
/// </para>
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
        int written = 0, removed = 0, notified = 0;

        foreach (var other in titles.Where(t => t.Id != titleId))
        {
            var pair = PairOrder.Of(titleId, other.Id);
            existing.TryGetValue(pair, out var candidate);

            if (decided.Contains(pair))
            {
                // Decided since it was proposed — a verdict copied by a merge, for one.
                if (candidate?.State == MatchCandidateState.Pending)
                {
                    context.TitleMatchCandidates.Remove(candidate);
                    removed++;
                }
                continue;
            }

            var score = DuplicateScorer.Score(subject, MatchSubject.From(other));

            // Reviewed but without a verdict: the verdict was invalidated as a mistake, so the
            // pair is proposed afresh, as if it had never been reviewed.
            var reopened = candidate is not null && candidate.State != MatchCandidateState.Pending;
            if (reopened) candidate!.State = MatchCandidateState.Pending;

            if (score.Tier == MatchTier.Discarded)
            {
                if (candidate is null) continue;
                context.TitleMatchCandidates.Remove(candidate);
                removed++;
                continue;
            }

            var wasStrong = !reopened && candidate?.Tier == MatchTier.Strong;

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

            if (score.Tier == MatchTier.Strong && !wasStrong)
            {
                context.Notifications.Add(Notify(candidate, target, other, now));
                notified++;
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Detected duplicates for title {TitleId}: {Written} candidate(s) kept, {Removed} dropped below the floor, {Notified} notified.",
            titleId, written, removed, notified);
    }

    private static Notification Notify(TitleMatchCandidate candidate, Title target, Title other, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        Kind = NotificationKind.DuplicatesDetected,
        Summary = Truncate($"Possible duplicate: {target.Name} ↔ {other.Name} ({candidate.Score})", 500),
        Payload = JsonSerializer.Serialize(
            new { candidateId = candidate.Id, titleAId = candidate.TitleAId, titleBId = candidate.TitleBId, score = candidate.Score }),
        CreatedAt = now
    };

    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..(length - 1)] + "…";
}
