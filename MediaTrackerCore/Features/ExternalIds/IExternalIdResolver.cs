using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;

namespace MediaTrackerCore.Features.ExternalIds;

public interface IExternalIdResolver
{
    /// <summary>
    /// Resolves a title against AniList and cross-maps the result. Writes the top candidate as
    /// <see cref="ResolutionState.Provisional"/> when it clears the confidence bar, retains the
    /// whole candidate set either way, and never overwrites an <see cref="ResolutionState.Approved"/>
    /// resolution.
    /// </summary>
    Task ResolveAsync(Guid titleId, CancellationToken cancellationToken = default);
}
