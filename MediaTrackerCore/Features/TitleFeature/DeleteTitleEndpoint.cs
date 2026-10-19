using FastEndpoints;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record DeleteTitleRequest
{
	public Guid Id { get; init; }
}

public sealed class DeleteTitleEndpoint(CoreContext db) : Endpoint<DeleteTitleRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Delete("{id:guid}");
		Group<TitlesGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(DeleteTitleRequest req, CancellationToken ct)
	{
		var rows = await db.Titles.Where(t => t.Id == req.Id).ExecuteDeleteAsync(ct);
		return rows == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
	}
}
