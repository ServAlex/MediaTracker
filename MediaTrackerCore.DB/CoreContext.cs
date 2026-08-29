using MediaTrackerCore.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.DB;

public class CoreContext(DbContextOptions<CoreContext> options) : DbContext(options)
{
	public DbSet<Title> Titles { get; set; }
	public DbSet<TitleSource> TitleSources { get; set; }
	public DbSet<RawChannelPost> RawChannelPosts { get; set; }
	public DbSet<TitleMatchCandidate> TitleMatchCandidates { get;set; }
	public DbSet<TitleMatchVerdict> TitleMatchVerdicts { get; set; }
	public DbSet<TitleMergeRecord> TitleMergeRecords { get; set; }
	public DbSet<Notification> Notifications { get; set; }
	public DbSet<BackgroundJob> BackgroundJobs { get; set; }

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.ConfigureDuplicateDetection();
	}
}