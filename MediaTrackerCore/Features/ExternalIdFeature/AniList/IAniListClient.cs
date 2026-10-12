namespace MediaTrackerCore.Features.ExternalIdFeature.AniList;

public interface IAniListClient
{
    Task<IReadOnlyList<AniListMedia>> SearchAsync(string search, CancellationToken cancellationToken = default);

    Task<AniListMedia?> GetWithRelationsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts TV entries in the prequel chain, so a first season is depth 1. Returns
    /// <see langword="null"/> when the entry is not a TV season at all — the question is
    /// meaningless for a movie or a special.
    /// </summary>
    /// <param name="countCap">
    /// Stop as soon as the count would exceed this, returning an inexact
    /// <see cref="SequelDepth"/>. Scoring only asks whether the depth equals the parsed season, so
    /// once the walk passes that number the answer is already decided and further queries buy
    /// nothing. Pass <see langword="null"/> for an exact answer — worth doing once for the winning
    /// candidate, whose depth is persisted and later compared against other titles.
    /// </param>
    Task<SequelDepth?> GetSequelDepthAsync(
        int id,
        int? countCap = null,
        CancellationToken cancellationToken = default);
}
