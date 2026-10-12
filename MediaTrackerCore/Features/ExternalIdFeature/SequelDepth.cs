namespace MediaTrackerCore.Features.ExternalIdFeature;

/// <summary>
/// Position of an entry in its prequel chain, possibly only bounded below.
/// </summary>
/// <remarks>
/// Scoring never needs the exact number — only whether it equals the parsed season — so the walk
/// stops as soon as that comparison is decided. <see cref="IsExact"/> false means "at least
/// <see cref="Value"/>", which is all the information required to reject a candidate.
/// </remarks>
public readonly record struct SequelDepth(int Value, bool IsExact)
{
    public bool Matches(int season) => IsExact && Value == season;

    public override string ToString() => IsExact ? Value.ToString() : $"at least {Value}";
}
