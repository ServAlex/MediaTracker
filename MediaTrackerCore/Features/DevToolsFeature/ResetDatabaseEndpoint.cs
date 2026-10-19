using FastEndpoints;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DevToolsFeature;

/// <summary>Every title and all that is about one: what detection, review, merging and the job queue kept.</summary>
public sealed class ResetDatabaseEndpoint(CoreContext db) : EndpointWithoutRequest<NoContent>
{
	public override void Configure()
	{
		Post("reset");
		Group<DevToolsGroup>();
	}

	public override async Task<NoContent> ExecuteAsync(CancellationToken ct)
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
}
