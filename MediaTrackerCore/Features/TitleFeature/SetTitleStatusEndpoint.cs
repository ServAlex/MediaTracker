using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record SetTitleStatusRequest
{
	public Guid Id { get; init; }

	[FromBody] public required SetTitleStatusDto Body { get; init; }
}

public sealed class SetTitleStatusEndpoint(CoreContext db) : Endpoint<SetTitleStatusRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Post("{id:guid}/status");
		Group<TitlesGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(SetTitleStatusRequest req, CancellationToken ct)
	{
		var rows = await db.Titles
			.Where(t => t.Id == req.Id)
			.ExecuteUpdateAsync(t => t.SetProperty(x => x.Status, req.Body.Status), ct);

		return rows == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
	}
}
