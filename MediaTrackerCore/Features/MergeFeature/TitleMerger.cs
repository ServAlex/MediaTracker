using System.Text.Json;
using System.Text.Json.Serialization;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.MergeFeature;

public enum MergeOutcome
{
    Merged,
    NotFound,
    SameTitle
}

/// <summary>
/// Folds one title into another: the loser's sources move to the winner, its names, tags and
/// links are kept on the winner, and the loser is deleted. See duplicate-detection.md, Merge.
/// </summary>
public sealed class TitleMerger(CoreContext db, IBackgroundJobQueue queue)
{
    private static readonly JsonSerializerOptions SnapshotOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <param name="scoreAtMerge">The detection score, when detection proposed the merge.</param>
    public async Task<MergeOutcome> MergeAsync(
        Guid loserId, Guid winnerId, string? mergedBy, int? scoreAtMerge, CancellationToken ct)
    {
        if (loserId == winnerId) return MergeOutcome.SameTitle;

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var winner = await db.Titles
                .Include(t => t.ExternalIds)
                .FirstOrDefaultAsync(t => t.Id == winnerId, ct);
            var loser = await db.Titles
                .AsNoTracking()
                .Include(t => t.Sources)
                .Include(t => t.ExternalIds)
                .FirstOrDefaultAsync(t => t.Id == loserId, ct);

            if (winner is null || loser is null) return MergeOutcome.NotFound;

            // One statement both demotes and relinks: a row leaves the partial "one primary per
            // title" index as it moves, so the winner never briefly holds two primaries. The index
            // is not deferrable, so relinking first and demoting after would fail.
            await db.TitleSources
                .Where(s => s.TitleId == loserId)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(s => s.IsPrimary, false)
                    .SetProperty(s => s.TitleId, winnerId), ct);

            // The loser's Name goes in whether or not it was edited; an unedited one is a source name
            // the winner now has anyway.
            winner.AlternativeNames = [.. winner.AlternativeNames
                .Concat(loser.AlternativeNames)
                .Append(loser.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)];
            winner.Tags = [.. winner.Tags.Concat(loser.Tags).Distinct(StringComparer.OrdinalIgnoreCase)];
            winner.ExternalLinks = [.. winner.ExternalLinks.Concat(loser.ExternalLinks).Distinct()];

            if (winner.Status == TitleStatus.NotDecided && loser.Status != TitleStatus.NotDecided)
                winner.Status = loser.Status;

            // A merge says both are one title, and an approved id says someone checked it, so a
            // checked id survives whichever side it was on. Two different approved ids cannot both
            // be right; the winner's stays and the loser's is in the snapshot.
            if (loser.ExternalIds.State == ResolutionState.Approved && winner.ExternalIds.State != ResolutionState.Approved)
            {
                // Only one title may hold an id approved, so the loser lets go of it first; the
                // snapshot below still records it as approved.
                await db.Titles
                    .Where(t => t.Id == loserId)
                    .ExecuteUpdateAsync(set => set.SetProperty(t => t.ExternalIds.State, ResolutionState.Provisional), ct);
                AdoptResolution(winner, loser);
            }

            await CopyVerdictsAsync(loserId, winnerId, ct);

            db.TitleMergeRecords.Add(new TitleMergeRecord
            {
                WinnerTitleId = winnerId,
                LoserTitleId = loserId,
                LoserSnapshot = JsonSerializer.Serialize(Snapshot(loser), SnapshotOptions),
                MergedAt = DateTime.UtcNow,
                MergedBy = mergedBy,
                ScoreAtMerge = scoreAtMerge
            });
            await db.SaveChangesAsync(ct);

            // Last: its sources have moved, so nothing cascades but its own candidates.
            await db.Titles.Where(t => t.Id == loserId).ExecuteDeleteAsync(ct);

            await transaction.CommitAsync(ct);
        }

        // After the commit: the queue saves through this context, and a duplicate enqueue it
        // swallows would otherwise have aborted the merge's transaction.
        await queue.EnqueueAsync(BackgroundJobKind.DetectDuplicates, winnerId, ct);

        return MergeOutcome.Merged;
    }

    /// <summary>
    /// "Not a duplicate" of X, said about the loser, holds for the winner too — they are one title.
    /// Copied rather than moved, so the original decision stays on record.
    /// </summary>
    private async Task CopyVerdictsAsync(Guid loserId, Guid winnerId, CancellationToken ct)
    {
        var loserVerdicts = await db.TitleMatchVerdicts
            .AsNoTracking()
            .Where(v => v.Verdict == MatchVerdict.NotDuplicate && (v.TitleAId == loserId || v.TitleBId == loserId))
            .ToListAsync(ct);
        if (loserVerdicts.Count == 0) return;

        var decided = (await db.TitleMatchVerdicts
                .Where(v => v.TitleAId == winnerId || v.TitleBId == winnerId)
                .Select(v => new { v.TitleAId, v.TitleBId })
                .ToListAsync(ct))
            .Select(v => (v.TitleAId, v.TitleBId))
            .ToHashSet();

        foreach (var verdict in loserVerdicts)
        {
            var other = verdict.TitleAId == loserId ? verdict.TitleBId : verdict.TitleAId;

            // Merging a pair once judged distinct overrules that verdict rather than inheriting it.
            if (other == winnerId) continue;

            var pair = PairOrder.Of(winnerId, other);
            if (!decided.Add(pair)) continue;

            db.TitleMatchVerdicts.Add(new TitleMatchVerdict
            {
                Id = Guid.NewGuid(),
                TitleAId = pair.A,
                TitleBId = pair.B,
                Verdict = MatchVerdict.NotDuplicate,
                ScoreAtDecision = verdict.ScoreAtDecision,
                DecidedAt = verdict.DecidedAt,
                DecidedBy = verdict.DecidedBy
            });
        }
    }

    /// <summary>The ids and what was read from that AniList entry, which belong together.</summary>
    private static void AdoptResolution(Title winner, Title loser)
    {
        winner.ExternalIds.AniListId = loser.ExternalIds.AniListId;
        winner.ExternalIds.MalId = loser.ExternalIds.MalId;
        winner.ExternalIds.AniDbId = loser.ExternalIds.AniDbId;
        winner.ExternalIds.State = loser.ExternalIds.State;
        winner.ExternalIds.ResolvedAt = loser.ExternalIds.ResolvedAt;
        winner.ExternalIds.ApprovedBy = loser.ExternalIds.ApprovedBy;
        winner.AiringSeason = loser.AiringSeason;
        winner.AiringYear = loser.AiringYear;
        winner.AiringStartDate = loser.AiringStartDate;
        winner.SequelDepth = loser.SequelDepth;
        winner.ExternalNames = loser.ExternalNames;
    }

    /// <summary>What the merge destroys: the loser's own fields, and which sources were its.</summary>
    private static object Snapshot(Title loser) => new
    {
        loser.Name,
        loser.AlternativeNames,
        loser.ExternalNames,
        loser.Status,
        loser.Tags,
        loser.ExternalLinks,
        ExternalIds = new
        {
            loser.ExternalIds.AniListId,
            loser.ExternalIds.MalId,
            loser.ExternalIds.AniDbId,
            loser.ExternalIds.State,
            loser.ExternalIds.ApprovedBy
        },
        loser.AiringSeason,
        loser.AiringYear,
        loser.SequelDepth,
        loser.AiringStartDate,
        PrimarySourceId = loser.Sources.FirstOrDefault(s => s.IsPrimary)?.Id,
        SourceIds = loser.Sources.Select(s => s.Id).ToList()
    };
}
