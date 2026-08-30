namespace MediaTrackerCore.Features.ExternalIds.AniList;

public interface IAniListClient
{
    Task<IReadOnlyList<AniListMedia>> SearchAsync(string search, CancellationToken cancellationToken = default);

    Task<AniListMedia?> GetWithRelationsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts entries in the prequel chain, so entry #1 is depth 1. Returns null when the walk hits
    /// the depth cap.
    /// </summary>
    Task<int?> GetSequelDepthAsync(int id, CancellationToken cancellationToken = default);
}
