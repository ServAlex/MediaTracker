using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;

namespace MediaTrackerCore.Features.ExternalIdFeature;

public interface IExternalIdResolver
{
    /// <summary>
    /// Resolves a title against AniList and cross-maps the result. Writes the top candidate as
    /// <see cref="ResolutionState.Provisional"/> when it clears the confidence bar, retains the
    /// whole candidate set either way, and never overwrites an <see cref="ResolutionState.Approved"/>
    /// resolution.
    /// </summary>
    Task ResolveAsync(Guid titleId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Applies an AniList entry a person chose, the way resolution applies its own winner: ids
    /// cross-mapped, airing season, sequel depth and names read from the entry. Written as
    /// <see cref="ResolutionState.Provisional"/>; approving it is the caller's next step.
    /// </summary>
    /// <returns>False when AniList has no such entry, or the title does not exist.</returns>
    Task<bool> SetAsync(Guid titleId, int aniListId, CancellationToken cancellationToken = default);

    /// <summary>
    /// A new title made from an AniList entry alone, named after it and applied as <see cref="SetAsync"/>
    /// applies one. It has no sources: no post introduced it.
    /// </summary>
    /// <returns>The new title, or null when AniList has no such entry.</returns>
    Task<Guid?> AddAsync(int aniListId, CancellationToken cancellationToken = default);
}
