using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record RetryExternalIdResolutionRequest
{
	public Guid Id { get; init; }
}

// For a title stuck at NoMatch after the user has edited things, or when the model or scoring
// weights have changed. Idempotent: enqueue dedupe means pressing it twice does nothing.
public sealed class RetryExternalIdResolutionEndpoint(CoreContext db, IBackgroundJobQueue queue)
	: Endpoint<RetryExternalIdResolutionRequest, Results<Accepted, NotFound, Conflict<string>>>
{
	public override void Configure()
	{
		Post("{id:guid}/retry-external-id-resolution");
		Group<TitlesGroup>();
	}

	public override async Task<Results<Accepted, NotFound, Conflict<string>>> ExecuteAsync(
		RetryExternalIdResolutionRequest req, CancellationToken ct)
	{
		var title = await db
			.Titles
			.Include(title => title.ExternalIds)
			.FirstOrDefaultAsync(t => t.Id == req.Id, ct);
		if (title is null) return TypedResults.NotFound();

		if (title.ExternalIds.State == ResolutionState.Approved)
			return TypedResults.Conflict("Title already has an approved external id.");

		await queue.EnqueueAsync(BackgroundJobKind.ResolveExternalIds, req.Id, ct);

		// Null means one was already queued, which is a success from the caller's point of view.
		return TypedResults.Accepted($"/titles/{req.Id}");
	}
}
