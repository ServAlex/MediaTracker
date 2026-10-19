using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.TitleSourceFeature;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed class CreateTitleEndpoint(
	CoreContext db,
	TitleMapper mapper,
	TitleSourceMapper sourceMapper,
	IBackgroundJobQueue queue) : Endpoint<CreateTitleDto, Created<TitleDto>>
{
	public override void Configure()
	{
		Post("/");
		Group<TitlesGroup>();
	}

	public override async Task<Created<TitleDto>> ExecuteAsync(CreateTitleDto dto, CancellationToken ct)
	{
		var entity = mapper.ToEntity(dto);
		entity.Id = Guid.NewGuid();
		entity.CreatedAt = DateTime.UtcNow;

		for (var i = 0; i < dto.Sources.Count; i++)
		{
			var source = sourceMapper.ToEntity(dto.Sources[i]);
			source.IsPrimary = i == 0;
			source.RegisteredDate = DateTime.UtcNow;
			entity.Sources.Add(source);
		}

		db.Titles.Add(entity);
		await db.SaveChangesAsync(ct);

		await queue.EnqueueAsync(BackgroundJobKind.ResolveExternalIds, entity.Id, ct);

		var result = mapper.ToDtoWithSources(entity);
		return TypedResults.Created($"/titles/{entity.Id}", result);
	}
}
