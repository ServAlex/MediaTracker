namespace MediaTrackerCore.DB.Entities;

/// <summary>
/// A human decision about a title pair, stored ordered by id (<c>TitleAId &lt; TitleBId</c>).
/// </summary>
/// <remarks>
/// <see cref="MatchVerdict.NotDuplicate"/> suppresses the pair permanently. Without this the sweep
/// re-surfaces every rejected pair on every run and the review queue becomes noise the user learns
/// to ignore. <see cref="ScoreAtDecision"/> is kept so that if the scorer later becomes far more
/// confident about a rejected pair, it can be deliberately re-asked.
/// </remarks>
public class TitleMatchVerdict
{
    public Guid Id { get; set; }

    public Guid TitleAId { get; set; }
    public Guid TitleBId { get; set; }

    public MatchVerdict Verdict { get; set; }

    public int ScoreAtDecision { get; set; }

    public DateTime DecidedAt { get; set; }

    public string? DecidedBy { get; set; }
}
