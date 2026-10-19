using FastEndpoints;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleSourceFeature;

public sealed record SetSourceParsedRequest
{
	public Guid SourceId { get; init; }

	[FromBody] public required ParsedSourceDto Body { get; init; }
}

/// <summary>Replaces what the last parse of the post gave, keeping everything else.</summary>
public sealed class SetSourceParsedEndpoint(CoreContext db, IBackgroundJobQueue queue)
	: Endpoint<SetSourceParsedRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Post("{sourceId:guid}/parsed");
		Group<TitleSourcesGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(SetSourceParsedRequest req, CancellationToken ct)
	{
		var titleId = await db.TitleSources.Where(s => s.Id == req.SourceId).Select(s => (Guid?)s.TitleId).FirstOrDefaultAsync(ct);
		if (titleId is null) return TypedResults.NotFound();

		var dto = req.Body;
		await db.TitleSources
			.Where(s => s.Id == req.SourceId)
			.ExecuteUpdateAsync(set => set
				.SetProperty(s => s.Names, dto.Names)
				.SetProperty(s => s.ParsedSeason, dto.ParsedSeason)
				.SetProperty(s => s.Year, dto.Year)
				.SetProperty(s => s.Tags, dto.Tags), ct);

		await MatchingInputChanged.FollowUpAsync(db, queue, titleId.Value, ct);

		return TypedResults.NoContent();
	}
}
