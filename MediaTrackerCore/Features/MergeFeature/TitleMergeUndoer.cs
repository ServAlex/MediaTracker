using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.MergeFeature;

/// <param name="SourcesLeft">The loser's sources still on the winner, which go back with it.</param>
public sealed record UndoableMerge(TitleMergeRecord Record, MergeSnapshot Loser, List<Guid> SourcesLeft);

/// <summary>
/// Takes a merged title back out of the one it went into, from the merge record: recreated under
/// its old id with its own fields and the sources still there, while the winner gives back what the
/// merge gave it. See duplicate-detection.md, Undoing a merge.
/// </summary>
public sealed class TitleMergeUndoer(CoreContext db, IBackgroundJobQueue queue)
{
	/// <summary>
	/// Merges into the title not undone yet, newest first. A merge into a title since merged on is
	/// reached once that later merge is undone.
	/// </summary>
	public async Task<List<UndoableMerge>> UndoableAsync(Guid titleId, CancellationToken ct)
	{
		var records = await db.TitleMergeRecords
			.AsNoTracking()
			.Where(r => r.WinnerTitleId == titleId && r.UndoneAt == null)
			.OrderByDescending(r => r.MergedAt)
			.ToListAsync(ct);
		if (records.Count == 0) return [];

		var onTitle = (await db.TitleSources
				.Where(s => s.TitleId == titleId)
				.Select(s => s.Id)
				.ToListAsync(ct))
			.ToHashSet();
		var loserIds = records.Select(r => r.LoserTitleId).ToList();
		var existing = (await db.Titles
				.Where(t => loserIds.Contains(t.Id))
				.Select(t => t.Id)
				.ToListAsync(ct))
			.ToHashSet();

		return records
			.Where(r => !existing.Contains(r.LoserTitleId))
			.Select(r => (Record: r, Loser: MergeSnapshot.Read(r.LoserSnapshot)))
			.Select(m => new UndoableMerge(m.Record, m.Loser, [.. m.Loser.SourceIds.Where(onTitle.Contains)]))
			// With none of its sources left, there is nothing to take back out.
			.Where(u => u.SourcesLeft.Count > 0)
			.ToList();
	}

	/// <returns>The restored title's id; null when the merge is gone or can no longer be undone.</returns>
	public async Task<Guid?> UndoAsync(Guid recordId, string undoneBy, CancellationToken ct)
	{
		Guid winnerId, restoredId;
		await using (var transaction = await db.Database.BeginTransactionAsync(ct))
		{
			var record = await db.TitleMergeRecords.FirstOrDefaultAsync(r => r.Id == recordId, ct);
			if (record is null) return null;
			var undoable = (await UndoableAsync(record.WinnerTitleId, ct)).FirstOrDefault(u => u.Record.Id == recordId);
			if (undoable is null) return null;

			var winner = await db.Titles
				.Include(t => t.Sources)
				.Include(t => t.ExternalIds)
				.FirstAsync(t => t.Id == record.WinnerTitleId, ct);
			var loser = undoable.Loser;
			// Null on records from before it was kept: what the winner had then is guessed from
			// the sources it keeps.
			var before = record.WinnerSnapshot is { } json ? MergeSnapshot.Read(json) : null;
			var staying = winner.Sources.Where(s => !undoable.SourcesLeft.Contains(s.Id)).ToList();

			var restored = new Title
			{
				Id = record.LoserTitleId,
				Name = loser.Name,
				AlternativeNames = loser.AlternativeNames,
				Status = loser.Status,
				Tags = loser.Tags,
				ExternalLinks = loser.ExternalLinks,
				CreatedAt = loser.CreatedAt ?? record.MergedAt
			};

			// The winner took the loser's approved id: it goes back, and the winner gets its own,
			// or looks one up when the record does not say what that was.
			if (loser.ExternalIds.State == ResolutionState.Approved
				&& winner.ExternalIds.State == ResolutionState.Approved
				&& winner.ExternalIds.AniListId == loser.ExternalIds.AniListId
				&& before?.ExternalIds.State != ResolutionState.Approved)
			{
				Resolve(winner, before);
				Resolve(restored, loser);
			}
			// The loser's id being the winner's is what merged them, as approving a held id does,
			// so it is looked up afresh.
			else if (loser.ExternalIds.AniListId is { } id && id != winner.ExternalIds.AniListId)
			{
				Resolve(restored, loser);
				if (loser.ExternalIds.State == ResolutionState.Approved
					&& await db.Titles.AnyAsync(t => t.ExternalIds.AniListId == id && t.ExternalIds.State == ResolutionState.Approved, ct))
				{
					restored.ExternalIds.State = ResolutionState.Provisional;
					restored.ExternalIds.ApprovedBy = null;
				}
			}

			if (before is { Status: TitleStatus.NotDecided }
				&& loser.Status != TitleStatus.NotDecided
				&& winner.Status == loser.Status)
				winner.Status = TitleStatus.NotDecided;

			winner.AlternativeNames = TakeBack(
				winner.AlternativeNames,
				loser.AlternativeNames.Append(loser.Name),
				before?.AlternativeNames ?? staying.SelectMany(s => s.Names));
			winner.Tags = TakeBack(winner.Tags, loser.Tags, before?.Tags ?? staying.SelectMany(s => s.Tags));
			winner.ExternalLinks = TakeBack(
				winner.ExternalLinks,
				loser.ExternalLinks,
				before?.ExternalLinks ?? staying.SelectMany(s => s.Links));

			// Apart: a returned approved id must leave the winner before the restored title takes it.
			await db.SaveChangesAsync(ct);
			db.Titles.Add(restored);
			await db.SaveChangesAsync(ct);

			await MoveSourcesAsync(undoable, winner, staying, before, ct);
			await ReturnVerdictsAsync(winner.Id, restored.Id, undoneBy, ct);

			record.UndoneAt = DateTime.UtcNow;
			record.UndoneBy = undoneBy;
			await db.SaveChangesAsync(ct);

			await transaction.CommitAsync(ct);
			(winnerId, restoredId) = (winner.Id, restored.Id);
		}

		await MatchingInputChanged.FollowUpAsync(db, queue, restoredId, ct);
		await MatchingInputChanged.FollowUpAsync(db, queue, winnerId, ct);
		return restoredId;
	}

	/// <summary>
	/// In one statement each, as the merge moved them: a row leaves the "one primary per title"
	/// index as it moves.
	/// </summary>
	private async Task MoveSourcesAsync(
		UndoableMerge undoable, Title winner, List<TitleSource> staying, MergeSnapshot? before, CancellationToken ct)
	{
		var moving = undoable.SourcesLeft;
		var primary = undoable.Loser.PrimarySourceId is { } own && moving.Contains(own)
			? own
			: winner.Sources.Where(s => moving.Contains(s.Id)).OrderBy(s => s.RegisteredDate).First().Id;
		await db.TitleSources
			.Where(s => moving.Contains(s.Id))
			.ExecuteUpdateAsync(set => set
				.SetProperty(s => s.TitleId, undoable.Record.LoserTitleId)
				.SetProperty(s => s.IsPrimary, s => s.Id == primary), ct);

		// One of the loser's had been made the winner's main source since.
		if (staying.Count == 0 || staying.Any(s => s.IsPrimary)) return;
		var main = before?.PrimarySourceId is { } earlier && staying.Any(s => s.Id == earlier)
			? earlier
			: staying.OrderBy(s => s.RegisteredDate).First().Id;
		await db.TitleSources
			.Where(s => s.Id == main)
			.ExecuteUpdateAsync(set => set.SetProperty(s => s.IsPrimary, true), ct);
	}

	/// <summary>
	/// The copies the merge made of the loser's verdicts go, and the two are recorded as not
	/// duplicates, as a split records them.
	/// </summary>
	private async Task ReturnVerdictsAsync(Guid winnerId, Guid restoredId, string undoneBy, CancellationToken ct)
	{
		var loserVerdicts = await db.TitleMatchVerdicts
			.AsNoTracking()
			.Where(v => v.TitleAId == restoredId || v.TitleBId == restoredId)
			.ToListAsync(ct);
		foreach (var verdict in loserVerdicts)
		{
			var other = verdict.TitleAId == restoredId ? verdict.TitleBId : verdict.TitleAId;
			if (other == winnerId) continue;

			var (a, b) = PairOrder.Of(winnerId, other);
			await db.TitleMatchVerdicts
				.Where(v => v.TitleAId == a
							&& v.TitleBId == b
							&& v.DecidedAt == verdict.DecidedAt
							&& v.DecidedBy == verdict.DecidedBy)
				.ExecuteDeleteAsync(ct);
		}

		var pair = PairOrder.Of(winnerId, restoredId);
		var between = await db.TitleMatchVerdicts.FirstOrDefaultAsync(v => v.TitleAId == pair.A && v.TitleBId == pair.B, ct);
		if (between is null)
		{
			between = new TitleMatchVerdict { Id = Guid.NewGuid(), TitleAId = pair.A, TitleBId = pair.B };
			db.TitleMatchVerdicts.Add(between);
		}

		between.Verdict = MatchVerdict.NotDuplicate;
		between.DecidedAt = DateTime.UtcNow;
		between.DecidedBy = undoneBy;
	}

	/// <summary>What the merge gave: <paramref name="given"/>, less what the winner had of its own.</summary>
	private static List<string> TakeBack(List<string> current, IEnumerable<string> given, IEnumerable<string> own)
	{
		var kept = own.ToHashSet(StringComparer.OrdinalIgnoreCase);
		var taken = given.Where(g => !kept.Contains(g)).ToHashSet(StringComparer.OrdinalIgnoreCase);
		return [.. current.Where(c => !taken.Contains(c))];
	}

	/// <summary>The ids and what was read from that AniList entry; none at all without a snapshot.</summary>
	private static void Resolve(Title title, MergeSnapshot? snapshot)
	{
		title.ExternalIds.AniListId = snapshot?.ExternalIds.AniListId;
		title.ExternalIds.MalId = snapshot?.ExternalIds.MalId;
		title.ExternalIds.AniDbId = snapshot?.ExternalIds.AniDbId;
		title.ExternalIds.State = snapshot?.ExternalIds.State ?? ResolutionState.Unresolved;
		title.ExternalIds.ResolvedAt = snapshot?.ExternalIds.ResolvedAt;
		title.ExternalIds.ApprovedBy = snapshot?.ExternalIds.ApprovedBy;
		title.AiringSeason = snapshot?.AiringSeason;
		title.AiringYear = snapshot?.AiringYear;
		title.AiringStartDate = snapshot?.AiringStartDate;
		title.SequelDepth = snapshot?.SequelDepth;
		title.ExternalNames = snapshot?.ExternalNames ?? [];
	}
}
