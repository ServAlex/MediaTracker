namespace MediaTrackerCore.DB.Entities;

/// <summary>
/// Both sides of a merge as they were just before it: enough to take the loser back out of the
/// winner and put each back as it was.
/// </summary>
public class TitleMergeRecord
{
	public Guid Id { get; set; }

	/// <summary>
	/// Not a foreign key either: the record outlives a winner later merged on, so undoing that
	/// later merge brings this one back within reach.
	/// </summary>
	public Guid WinnerTitleId { get; set; }

	/// <summary>Not a foreign key — the loser row is deleted by the merge.</summary>
	public Guid LoserTitleId { get; set; }

	/// <summary>JSON snapshot of the loser as it was immediately before the merge.</summary>
	public required string LoserSnapshot { get; set; }

	/// <summary>JSON snapshot of the winner just before the merge; null on records older than it.</summary>
	public string? WinnerSnapshot { get; set; }

	/// <summary>The detection score that proposed it; null when it was not proposed by detection.</summary>
	public int? ScoreAtMerge { get; set; }

	public DateTime MergedAt { get; set; }

	public string? MergedBy { get; set; }

	/// <summary>Set once the loser has been taken back out, so the merge is not offered again.</summary>
	public DateTime? UndoneAt { get; set; }

	public string? UndoneBy { get; set; }
}
