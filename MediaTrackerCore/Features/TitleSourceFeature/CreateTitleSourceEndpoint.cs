using FastEndpoints;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleSourceFeature;

public sealed record CreateTitleSourceRequest
{
	public Guid TitleId { get; init; }

	[FromBody] public required CreateTitleSourceDto Body { get; init; }
}

public sealed class CreateTitleSourceEndpoint(CoreContext db, TitleSourceMapper mapper, IBackgroundJobQueue queue)
	: Endpoint<CreateTitleSourceRequest, Results<Created<TitleSourceDto>, NotFound>>
{
	public override void Configure()
	{
		Post("/titles/{titleId:guid}/sources");
		Description(d => d.WithTags(TitleSourcesGroup.Tag));
	}

	public override async Task<Results<Created<TitleSourceDto>, NotFound>> ExecuteAsync(CreateTitleSourceRequest req, CancellationToken ct)
	{
		var titleExists = await db.Titles.AnyAsync(t => t.Id == req.TitleId, ct);
		if (!titleExists) return TypedResults.NotFound();

		var hasExistingSources = await db.TitleSources.AnyAsync(s => s.TitleId == req.TitleId, ct);

		var entity = mapper.ToEntity(req.Body);
		entity.Id = Guid.NewGuid();
		entity.TitleId = req.TitleId;
		entity.RegisteredDate = DateTime.UtcNow;
		entity.IsPrimary = !hasExistingSources; // first source for a title is always primary

		db.TitleSources.Add(entity);
		await db.SaveChangesAsync(ct);

		await MatchingInputChanged.FollowUpAsync(db, queue, req.TitleId, ct);

		return TypedResults.Created($"/title-sources/{entity.Id}", mapper.ToDto(entity));
	}
}
