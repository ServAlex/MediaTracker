using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DevToolsFeature;

public static class DevToolsEndpoints
{
	public static RouteGroupBuilder MapDevToolsEndpoints(this RouteGroupBuilder group)
	{
		group.MapPost("/reset", Reset);
		group.MapGet("/db-info", GetDbInfo);
		group.MapGet("/migrations", GetMigrationStatus);
		return group;
	}

	/// <summary>Every title and all that is about one: what detection, review, merging and the job queue kept.</summary>
	private static async Task<NoContent> Reset(CoreContext db, CancellationToken ct)
	{
		await using var transaction = await db.Database.BeginTransactionAsync(ct);

		await db.BackgroundJobs.ExecuteDeleteAsync(ct);
		await db.Notifications.ExecuteDeleteAsync(ct);
		await db.TitleMatchVerdicts.ExecuteDeleteAsync(ct);
		await db.TitleMatchCandidates.ExecuteDeleteAsync(ct);
		await db.TitleMergeRecords.ExecuteDeleteAsync(ct);
		await db.TitleSources.ExecuteDeleteAsync(ct);
		await db.Titles.ExecuteDeleteAsync(ct);

		await transaction.CommitAsync(ct);

		return TypedResults.NoContent();
	}

	static async Task<ContentHttpResult> GetDbInfo(CoreContext db, CancellationToken ct)
	{
		var titleCount = await db.Titles.CountAsync(ct);
		var sourceCount = await db.TitleSources.CountAsync(ct);
		var titlesWithoutPrimary = await db.Titles
			.Where(t => t.Sources.Any() && !t.Sources.Any(s => s.IsPrimary))
			.CountAsync(ct);

		var summary = $"""
		               Titles: {titleCount}
		               Sources: {sourceCount}
		               Titles missing a primary source: {titlesWithoutPrimary}
		               """;

		return TypedResults.Text(summary);
	}

	static async Task<ContentHttpResult> GetMigrationStatus(CoreContext db, CancellationToken ct)
	{
		var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToList();
		var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();

		var summary = $"""
		               Applied ({applied.Count}):
		               {string.Join('\n', applied.Select(m => $"  - {m}"))}

		               Pending ({pending.Count}):
		               {(pending.Count > 0 ? string.Join('\n', pending.Select(m => $"  - {m}")) : "  (none)")}
		               """;

		return TypedResults.Text(summary);
	}
}