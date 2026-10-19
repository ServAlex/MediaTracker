using FastEndpoints;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record RemoveTitleTagRequest
{
	public Guid Id { get; init; }

	[QueryParam(IsRequired = true)] public string Tag { get; init; } = "";
}

public sealed class RemoveTitleTagEndpoint(CoreContext db) : Endpoint<RemoveTitleTagRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Delete("{id:guid}/tags");
		Group<TitlesGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(RemoveTitleTagRequest req, CancellationToken ct)
	{
		var rows = await db.Database.ExecuteSqlInterpolatedAsync(
			$"""UPDATE "Titles" SET "Tags" = array_remove("Tags", {req.Tag}) WHERE "Id" = {req.Id}""", ct);

		return rows > 0 ? TypedResults.NoContent() : TypedResults.NotFound();
	}
}
