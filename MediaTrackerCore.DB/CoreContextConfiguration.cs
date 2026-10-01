using MediaTrackerCore.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.DB;

/// <summary>
/// Model configuration for the duplicate-detection entities. Fold into <c>CoreContext</c>'s
/// <c>OnModelCreating</c>, or keep as an extension called from it.
/// </summary>
internal static class CoreContextConfiguration
{
    public static void ConfigureDuplicateDetection(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Title>(title =>
        {
            // Owned, stored inline on the titles table — one resolution per title.
            title.OwnsOne(t => t.ExternalIds, ids =>
            {
                ids.Property(i => i.State).HasConversion<string>();

                // Any number of titles may hold an id provisionally, one approved. Two approved
                // holders would be one title, so approving the second merges it instead
                // (ExternalIdApproval); this index is what stops that from being skipped.
                ids.HasIndex(i => i.AniListId)
                    .IsUnique()
                    .HasFilter("\"ExternalIds_AniListId\" IS NOT NULL AND \"ExternalIds_State\" = 'Approved'");
            });

            // Candidate set is read whole or not at all, so JSON beats a side table.
            title.OwnsMany(t => t.ResolutionCandidates, c =>
            {
                c.ToJson();
                c.Property(x => x.Season).HasConversion<string>();
            });

            title.Property(t => t.Status).HasConversion<string>();
            title.Property(t => t.AiringSeason).HasConversion<string>();

            title.HasIndex(t => t.Name);
            title.HasIndex(t => new { t.AiringYear, t.AiringSeason });
        });

        modelBuilder.Entity<TitleSource>(source =>
        {
            source.HasMany(s => s.RawPosts)
                .WithOne(p => p.TitleSource)
                .HasForeignKey(p => p.TitleSourceId)
                .OnDelete(DeleteBehavior.Cascade);

            // Exactly one primary source per title. Do not weaken to a plain index — application
            // logic (first source is primary; promote demotes the incumbent in the same operation)
            // is the happy path, and this is what stops a concurrent promote from producing two.
            // EF already indexes the TitleId FK for lookups, so this partial index is purely the
            // invariant, not a query optimisation.
            source.HasIndex(s => s.TitleId)
                .IsUnique()
                .HasFilter("\"IsPrimary\" = true");
        });

        modelBuilder.Entity<TitleMatchCandidate>(candidate =>
        {
            candidate.OwnsMany(c => c.Evidence, e => e.ToJson());

            candidate.Property(c => c.Tier).HasConversion<string>();
            candidate.Property(c => c.State).HasConversion<string>();

            candidate.HasOne(c => c.TitleA)
                .WithMany()
                .HasForeignKey(c => c.TitleAId)
                .OnDelete(DeleteBehavior.Cascade);

            candidate.HasOne(c => c.TitleB)
                .WithMany()
                .HasForeignKey(c => c.TitleBId)
                .OnDelete(DeleteBehavior.Cascade);

            // Ordered pair: (A,B) and (B,A) are the same proposal and must not both exist.
            candidate.HasIndex(c => new { c.TitleAId, c.TitleBId }).IsUnique();
            candidate.ToTable(t => t.HasCheckConstraint(
                "CK_TitleMatchCandidate_OrderedPair", "\"TitleAId\" < \"TitleBId\""));

            // The review queue reads pending candidates worst-score-last.
            candidate.HasIndex(c => new { c.State, c.Score });
        });

        modelBuilder.Entity<TitleMatchVerdict>(verdict =>
        {
            verdict.Property(v => v.Verdict).HasConversion<string>();

            // No FK: a verdict must outlive a merge that deletes one of its titles, or the
            // suppression it encodes would vanish exactly when it starts mattering.
            verdict.HasIndex(v => new { v.TitleAId, v.TitleBId }).IsUnique();
            verdict.ToTable(t => t.HasCheckConstraint(
                "CK_TitleMatchVerdict_OrderedPair", "\"TitleAId\" < \"TitleBId\""));
        });

        modelBuilder.Entity<TitleMergeRecord>(record =>
        {
            record.Property(r => r.LoserSnapshot).HasColumnType("jsonb");

            record.HasOne(r => r.WinnerTitle)
                .WithMany()
                .HasForeignKey(r => r.WinnerTitleId)
                .OnDelete(DeleteBehavior.Cascade);

            record.HasIndex(r => r.LoserTitleId);
        });

        modelBuilder.Entity<Notification>(notification =>
        {
            notification.Property(n => n.Kind).HasConversion<string>();
            notification.Property(n => n.Payload).HasColumnType("jsonb");

            // The bot's poll: undelivered, oldest first.
            notification.HasIndex(n => new { n.DeliveredToTelegramAt, n.CreatedAt });
        });

        modelBuilder.Entity<BackgroundJob>(job =>
        {
            job.Property(j => j.Kind).HasConversion<string>();
            job.Property(j => j.State).HasConversion<string>();

            // The poller's claim query: pending jobs that are due, oldest first.
            job.HasIndex(j => new { j.State, j.NextAttemptAt });

            // At most one outstanding job of a kind per target. Cheap insurance against the
            // re-entrancy question left open in duplicate-detection.md: approving an id enqueues
            // detection, and a merge is also a reason to re-detect.
            //
            // Because this covers Running as well as Pending, a job abandoned by a crashed process
            // would block its target forever — which is what BackgroundJobProcessor's stale-job
            // reclaim exists to prevent. The two are a pair; do not remove one without the other.
            job.HasIndex(j => new { j.Kind, j.TargetId })
                .IsUnique()
                .HasFilter("\"State\" IN ('Pending', 'Running') AND \"TargetId\" IS NOT NULL");
        });
    }
}
