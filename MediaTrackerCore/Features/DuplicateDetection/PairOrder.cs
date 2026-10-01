namespace MediaTrackerCore.Features.DuplicateDetection;

/// <summary>
/// Orders a title pair the way the database's <c>TitleAId &lt; TitleBId</c> check does.
/// </summary>
/// <remarks>
/// Postgres compares uuids byte by byte, which is the order of their lowercase hex text.
/// <see cref="Guid.CompareTo(Guid)"/> makes no promise to agree, so it is not used.
/// </remarks>
public static class PairOrder
{
    public static (Guid A, Guid B) Of(Guid x, Guid y) =>
        string.CompareOrdinal(x.ToString("N"), y.ToString("N")) < 0 ? (x, y) : (y, x);
}
