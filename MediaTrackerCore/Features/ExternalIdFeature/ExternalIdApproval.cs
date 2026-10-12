using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.MergeFeature;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace MediaTrackerCore.Features.ExternalIdFeature;

public enum ApprovalOutcome
{
    Approved,
    NotFound,

    /// <summary>No provisional id to confirm; <see cref="ApprovalResult.State"/> says what there is.</summary>
    NothingToApprove
}

public sealed record ApprovalResult(ApprovalOutcome Outcome, ResolutionState? State = null, Guid? MergedInto = null);

/// <summary>
/// The resolver writes its top candidate as Provisional; approval is a human saying it is right.
/// An id another title already has approved means the two are one title, so approving it merges
/// this title into that one rather than approving a second holder.
/// </summary>
public sealed class ExternalIdApproval(
    CoreContext context,
    IBackgroundJobQueue queue,
    IOptions<ExternalIdOptions> options,
    TitleMerger merger)
{
    private const string ApprovedIdIndex = "IX_Titles_ExternalIds_AniListId";
    private const string UniqueViolation = "23505";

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

        if (await ApprovedHolderAsync(title, ct) is { } holder)
            return await MergeIntoAsync(id, holder, approvedBy, ct);

        title.ExternalIds.State = ResolutionState.Approved;
        title.ExternalIds.ApprovedBy = approvedBy;
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
                                          {
                                              SqlState: UniqueViolation,
                                              ConstraintName: ApprovedIdIndex
                                          })
        {
            // Another title with this id was approved between the check and this write. The
            // index let only one through; this one becomes the merge it would have been.
            context.ChangeTracker.Clear();
            var winner = await ApprovedHolderAsync(title, ct)
                ?? throw new InvalidOperationException($"Approved holder of AniList {title.ExternalIds.AniListId} vanished.", e);
            return await MergeIntoAsync(id, winner, approvedBy, ct);
        }

        if (options.Value.DetectDuplicatesOnApproval)
            await queue.EnqueueAsync(BackgroundJobKind.DetectDuplicates, id, ct);

        return new ApprovalResult(ApprovalOutcome.Approved);
    }

    private Task<Guid?> ApprovedHolderAsync(Title title, CancellationToken ct) =>
        context.Titles
            .Where(t => t.Id != title.Id
                        && t.ExternalIds.AniListId == title.ExternalIds.AniListId
                        && t.ExternalIds.State == ResolutionState.Approved)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(ct);

    private async Task<ApprovalResult> MergeIntoAsync(Guid id, Guid holder, string approvedBy, CancellationToken ct) =>
        await merger.MergeAsync(id, holder, approvedBy, null, ct) == MergeOutcome.Merged
            ? new ApprovalResult(ApprovalOutcome.Approved, MergedInto: holder)
            : new ApprovalResult(ApprovalOutcome.NotFound);
}
