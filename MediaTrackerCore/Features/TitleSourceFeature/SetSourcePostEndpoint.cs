using FastEndpoints;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleSourceFeature;

public sealed record SetSourcePostRequest
{
	public Guid SourceId { get; init; }

	[FromBody] public required SourcePostDto Body { get; init; }
}

/// <summary>Points the source at a newer post from its channel; what was parsed and its tags stay.</summary>
public sealed class SetSourcePostEndpoint(CoreContext db) : Endpoint<SetSourcePostRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Post("{sourceId:guid}/post");
		Group<TitleSourcesGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(SetSourcePostRequest req, CancellationToken ct)
	{
		var dto = req.Body;
		var updated = await db.TitleSources
			.Where(s => s.Id == req.SourceId)
			.ExecuteUpdateAsync(set => set
				.SetProperty(s => s.Link, dto.Link)
				.SetProperty(s => s.ReleaserName, dto.ReleaserName)
				.SetProperty(s => s.OriginalDate, dto.OriginalDate), ct);

		return updated == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
	}
}
