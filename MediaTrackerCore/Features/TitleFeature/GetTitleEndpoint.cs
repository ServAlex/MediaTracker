using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record GetTitleRequest
{
	public Guid Id { get; init; }
}

public sealed class GetTitleEndpoint(CoreContext db, TitleMapper mapper) : Endpoint<GetTitleRequest, Results<Ok<TitleDto>, NotFound>>
{
	public override void Configure()
	{
		Get("{id:guid}");
		Group<TitlesGroup>();
	}

	public override async Task<Results<Ok<TitleDto>, NotFound>> ExecuteAsync(GetTitleRequest req, CancellationToken ct)
	{
		var title = await db
			.Titles
			// All sources, not just the primary: AggregatedNames is built from every one.
			.Include(t => t.Sources)
			.AsNoTracking()
			.FirstOrDefaultAsync(t => t.Id == req.Id, ct);

		if (title is null) return TypedResults.NotFound();

		var dto = mapper.ToDtoWithSources(title);
		var lookup = await ExternalIdLookupAsync(req.Id, ct);
		return TypedResults.Ok(dto with { ExternalIds = dto.ExternalIds with { Lookup = lookup } });
	}

	/// <summary>The title's latest resolution job, unless it succeeded.</summary>
	private async Task<ExternalIdLookupDto?> ExternalIdLookupAsync(Guid titleId, CancellationToken ct)
	{
		var job = await db.BackgroundJobs
			.Where(j => j.Kind == BackgroundJobKind.ResolveExternalIds && j.TargetId == titleId)
			.OrderByDescending(j => j.CreatedAt)
			.Select(j => new { j.State, j.Error })
			.FirstOrDefaultAsync(ct);

		return job?.State switch
		{
			BackgroundJobState.Pending => new ExternalIdLookupDto(ExternalIdLookupState.Queued, job.Error),
			BackgroundJobState.Running => new ExternalIdLookupDto(ExternalIdLookupState.Running, job.Error),
			BackgroundJobState.Failed => new ExternalIdLookupDto(ExternalIdLookupState.Failed, job.Error),
			_ => null
		};
	}
}
