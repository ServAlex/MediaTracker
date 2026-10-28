using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Features.TitleFeature;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleSourceFeature;

public sealed record SplitTitleSourceRequest
{
	public Guid SourceId { get; init; }

	[FromBody] public required SplitSourceDto Body { get; init; }
}

/// <summary>
/// Moves a wrongly joined or merged source to a title of its own, which is then looked up like a
/// new one. Splitting says the two are different titles, so it also records them as not duplicates.
/// </summary>
/// <remarks>The main source is refused: the title would be left without one, and is named after it.</remarks>
public sealed class SplitTitleSourceEndpoint(CoreContext db, TitleMapper mapper, IBackgroundJobQueue queue)
	: Endpoint<SplitTitleSourceRequest, Results<Created<TitleDto>, NotFound, Conflict>>
{
	public override void Configure()
	{
		Post("{sourceId:guid}/split");
		Group<TitleSourcesGroup>();
	}

	public override async Task<Results<Created<TitleDto>, NotFound, Conflict>> ExecuteAsync(SplitTitleSourceRequest req, CancellationToken ct)
	{
		var source = await db.TitleSources.FirstOrDefaultAsync(s => s.Id == req.SourceId, ct);
		if (source is null) return TypedResults.NotFound();
		if (source.IsPrimary) return TypedResults.Conflict();

		var from = source.TitleId;
		var split = new Title
		{
			Id = Guid.NewGuid(),
			// As a forward names a new title: its first name, else its first tag, else its link.
			Name = source.Names.FirstOrDefault() ?? source.Tags.FirstOrDefault()?.TrimStart('#').Replace('_', ' ') ?? source.Link,
			Status = TitleStatus.NotDecided,
			CreatedAt = DateTime.UtcNow
		};
		db.Titles.Add(split);
		source.TitleId = split.Id;
		source.IsPrimary = true;

		var (a, b) = PairOrder.Of(from, split.Id);
		db.TitleMatchVerdicts.Add(new TitleMatchVerdict
		{
			Id = Guid.NewGuid(),
			TitleAId = a,
			TitleBId = b,
			Verdict = MatchVerdict.NotDuplicate,
			DecidedAt = DateTime.UtcNow,
			DecidedBy = req.Body.SplitBy
		});

		await db.SaveChangesAsync(ct);

		await queue.EnqueueAsync(BackgroundJobKind.ResolveExternalIds, split.Id, ct);
		await MatchingInputChanged.FollowUpAsync(db, queue, from, ct);

		split.Sources = [source];
		return TypedResults.Created($"/titles/{split.Id}", mapper.ToDtoWithSources(split));
	}
}
