using MediaTrackerCore.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.DB;

public class CoreContext(DbContextOptions<CoreContext> options) : DbContext(options)
{
	public DbSet<Title> Titles { get; set; }
	public DbSet<TitleSource> TitleSources { get; set; }

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder
			.Entity<TitleSource>()
			.HasIndex(s => s.TitleId)
			.IsUnique()
			.HasFilter("\"IsPrimary\" = true");
	}
}