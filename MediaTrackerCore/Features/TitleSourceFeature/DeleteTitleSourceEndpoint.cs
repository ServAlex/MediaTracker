using FastEndpoints;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleSourceFeature;

public sealed record DeleteTitleSourceRequest
{
	public Guid SourceId { get; init; }
}

public sealed class DeleteTitleSourceEndpoint(CoreContext db) : Endpoint<DeleteTitleSourceRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Delete("{sourceId:guid}");
		Group<TitleSourcesGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(DeleteTitleSourceRequest req, CancellationToken ct)
	{
		var entity = await db.TitleSources.FirstOrDefaultAsync(s => s.Id == req.SourceId, ct);
		if (entity is null) return TypedResults.NotFound();

		db.TitleSources.Remove(entity);
		await db.SaveChangesAsync(ct);

		if (entity.IsPrimary)
		{
			var nextPrimary = await db.TitleSources
				.Where(s => s.TitleId == entity.TitleId)
				.OrderBy(s => s.RegisteredDate)
				.FirstOrDefaultAsync(ct);

			if (nextPrimary is not null)
			{
				nextPrimary.IsPrimary = true;
				await db.SaveChangesAsync(ct);
			}
		}

		return TypedResults.NoContent();
	}
}
