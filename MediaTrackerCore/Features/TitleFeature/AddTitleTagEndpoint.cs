using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record AddTitleTagRequest
{
	public Guid Id { get; init; }

	[FromBody] public required TitleTagDto Body { get; init; }
}

/// <summary>A tag the title has in any case is not added again.</summary>
public sealed class AddTitleTagEndpoint(CoreContext db) : Endpoint<AddTitleTagRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Post("{id:guid}/tags");
		Group<TitlesGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(AddTitleTagRequest req, CancellationToken ct)
	{
		// Appended in SQL rather than read and written back, so two edits at once both land.
		var rows = await db.Database.ExecuteSqlInterpolatedAsync($"""
			UPDATE "Titles" SET "Tags" = array_append("Tags", {req.Body.Tag})
			WHERE "Id" = {req.Id} AND NOT EXISTS (SELECT 1 FROM unnest("Tags") t WHERE lower(t) = lower({req.Body.Tag}))
			""", ct);

		return rows > 0 || await db.Titles.AnyAsync(t => t.Id == req.Id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
	}
}
