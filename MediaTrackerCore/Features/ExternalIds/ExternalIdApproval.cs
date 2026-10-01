using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MediaTrackerCore.Features.ExternalIds;

public enum ApprovalOutcome
{
    Approved,
    NotFound,

    /// <summary>No provisional id to confirm; <see cref="ApprovalResult.State"/> says what there is.</summary>
    NothingToApprove
}

public sealed record ApprovalResult(ApprovalOutcome Outcome, ResolutionState? State = null, Guid? MergedInto = null);

/// <summary>
/// The resolver writes its top candidate as Provisional; approval is a human saying it is right,
/// which is what lets a matching id be decisive during duplicate detection.
/// </summary>
public sealed class ExternalIdApproval(
    CoreContext context,
    IBackgroundJobQueue queue,
    IOptions<ExternalIdOptions> options)
{
    public async Task<ApprovalResult> ApproveAsync(Guid id, string approvedBy, CancellationToken ct)
    {
        var title = await context
            .Titles
            .Include(title => title.ExternalIds)
            .FirstOrDefaultAsync(t => t.Id == id, ct);
        if (title is null) return new ApprovalResult(ApprovalOutcome.NotFound);

        // Approving twice is the same as approving once, so a repeated press is not an error.
        if (title.ExternalIds.State == ResolutionState.Approved) return new ApprovalResult(ApprovalOutcome.Approved);

        if (title.ExternalIds.State != ResolutionState.Provisional)
            return new ApprovalResult(ApprovalOutcome.NothingToApprove, title.ExternalIds.State);

        title.ExternalIds.State = ResolutionState.Approved;
        title.ExternalIds.ApprovedBy = approvedBy;
        await context.SaveChangesAsync(ct);

        if (options.Value.DetectDuplicatesOnApproval)
            await queue.EnqueueAsync(BackgroundJobKind.DetectDuplicates, id, ct);

        return new ApprovalResult(ApprovalOutcome.Approved);
    }
}
