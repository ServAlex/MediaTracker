using FastEndpoints;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DevToolsFeature;

public sealed class GetMigrationStatusEndpoint(CoreContext db) : EndpointWithoutRequest<ContentHttpResult>
{
	public override void Configure()
	{
		Get("migrations");
		Group<DevToolsGroup>();
	}

	public override async Task<ContentHttpResult> ExecuteAsync(CancellationToken ct)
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
