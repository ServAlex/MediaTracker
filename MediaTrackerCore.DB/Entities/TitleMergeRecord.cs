namespace MediaTrackerCore.DB.Entities;

/// <summary>
/// Forensic record of a merge. Not an undo log — recovery from a bad merge is a reprocess over
/// retained <see cref="RawChannelPost"/> data.
/// </summary>
/// <remarks>
/// What a bad merge destroys, and this snapshot is the only trace of: the loser's
/// <c>Status</c>, its edited <c>CustomName</c>, and its user-curated <c>Tags</c>. Everything else
/// re-derives from the raw posts.
/// </remarks>
public class TitleMergeRecord
{
    public Guid Id { get; set; }

    public Guid WinnerTitleId { get; set; }
    public Title? WinnerTitle { get; set; }

    /// <summary>Not a foreign key — the loser row is deleted by the merge.</summary>
    public Guid LoserTitleId { get; set; }

    /// <summary>JSON snapshot of the loser as it was immediately before the merge.</summary>
    public required string LoserSnapshot { get; set; }

    public int ScoreAtMerge { get; set; }

    public DateTime MergedAt { get; set; }

    public string? MergedBy { get; set; }
}
