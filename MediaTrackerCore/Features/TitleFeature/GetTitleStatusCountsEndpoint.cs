using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed class GetTitleStatusCountsEndpoint(CoreContext db) : EndpointWithoutRequest<Ok<List<TitleStatusCountDto>>>
{
	public override void Configure()
	{
		Get("status-counts");
		Group<TitlesGroup>();
	}

	public override async Task<Ok<List<TitleStatusCountDto>>> ExecuteAsync(CancellationToken ct)
	{
		var counts = await db.Titles
			.GroupBy(t => t.Status)
			.Select(g => new TitleStatusCountDto(g.Key, g.Count()))
			.ToListAsync(ct);

		var countsByStatus = counts.ToDictionary(c => c.Status, c => c.Count);

		var result = Enum.GetValues<TitleStatus>()
			.Select(status => new TitleStatusCountDto(status, countsByStatus.GetValueOrDefault(status)))
			.ToList();

		return TypedResults.Ok(result);
	}
}
