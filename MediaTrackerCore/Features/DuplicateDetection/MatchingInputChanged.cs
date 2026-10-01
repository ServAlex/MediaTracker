using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DuplicateDetection;

/// <summary>
/// What to queue when something the matching reads — names, sources, tags — changes on a title.
/// </summary>
/// <remarks>
/// Unapproved, the external id may change with it, so resolution runs, and detection follows
/// when it completes. Approved, the id is settled and only detection needs to run again.
/// </remarks>
public static class MatchingInputChanged
{
    public static async Task FollowUpAsync(CoreContext db, IBackgroundJobQueue queue, Guid titleId, CancellationToken ct)
    {
        var state = await db.Titles
            .Where(t => t.Id == titleId)
            .Select(t => (ResolutionState?)t.ExternalIds.State)
            .FirstOrDefaultAsync(ct);

        if (state is null) return;

        await queue.EnqueueAsync(
            state == ResolutionState.Approved ? BackgroundJobKind.DetectDuplicates : BackgroundJobKind.ResolveExternalIds,
            titleId,
            ct);
    }
}
