using FastEndpoints;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DevToolsFeature;

public sealed class GetDbInfoEndpoint(CoreContext db) : EndpointWithoutRequest<ContentHttpResult>
{
	public override void Configure()
	{
		Get("db-info");
		Group<DevToolsGroup>();
	}

	public override async Task<ContentHttpResult> ExecuteAsync(CancellationToken ct)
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
}
