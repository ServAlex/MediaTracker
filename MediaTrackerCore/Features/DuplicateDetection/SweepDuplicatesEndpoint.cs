using FastEndpoints;
using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DuplicateDetection;

/// <summary>
/// Detection for every title, for when it has not run or the scorer changed. A title that
/// already has a job waiting keeps that one.
/// </summary>
public sealed class SweepDuplicatesEndpoint(CoreContext db, IBackgroundJobQueue queue) : EndpointWithoutRequest<Ok<SweepResultDto>>
{
	public override void Configure()
	{
		Post("sweep");
		Group<DuplicatesGroup>();
	}

	public override async Task<Ok<SweepResultDto>> ExecuteAsync(CancellationToken ct)
	{
		var titleIds = await db.Titles.Select(t => t.Id).ToListAsync(ct);

		var queued = 0;
		foreach (var titleId in titleIds)
			if (await queue.EnqueueAsync(BackgroundJobKind.DetectDuplicates, titleId, ct) is not null)
				queued++;

		return TypedResults.Ok(new SweepResultDto(titleIds.Count, queued));
	}
}
