using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record RenameTitleRequest
{
	public Guid Id { get; init; }

	[FromBody] public required RenameTitleDto Body { get; init; }
}

// Rename and the tag edits write one column each, so a job changing another meanwhile keeps its write.
public sealed class RenameTitleEndpoint(CoreContext db, IBackgroundJobQueue queue)
	: Endpoint<RenameTitleRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Post("{id:guid}/name");
		Group<TitlesGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(RenameTitleRequest req, CancellationToken ct)
	{
		var rows = await db.Titles
			.Where(t => t.Id == req.Id && t.Name != req.Body.Name)
			.ExecuteUpdateAsync(t => t.SetProperty(x => x.Name, req.Body.Name), ct);

		if (rows > 0)
			await MatchingInputChanged.FollowUpAsync(db, queue, req.Id, ct);

		return rows > 0 || await db.Titles.AnyAsync(t => t.Id == req.Id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
	}
}
