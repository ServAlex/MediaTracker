using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.TitleFeature;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.MergeFeature;

public static class MergeEndpoints
{
    public static RouteGroupBuilder MapMergeEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/merge-into/{targetId:guid}", MergeInto);
        return group;
    }

    public static void AddMergeServices(this IServiceCollection services)
    {
        services.AddScoped<TitleMerger>();
    }

    private static async Task<Results<Ok<TitleDto>, NotFound, BadRequest<string>>> MergeInto(
        Guid id,
        Guid targetId,
        MergeTitlesDto dto,
        TitleMerger merger,
        CoreContext db,
        TitleMapper mapper,
        CancellationToken ct)
    {
        switch (await merger.MergeAsync(id, targetId, dto.MergedBy, null, ct))
        {
            case MergeOutcome.SameTitle:
                return TypedResults.BadRequest("A title cannot be merged into itself.");
            case MergeOutcome.NotFound:
                return TypedResults.NotFound();
        }

        var winner = await db.Titles
            .AsNoTracking()
            .Include(t => t.Sources)
            .FirstAsync(t => t.Id == targetId, ct);

        return TypedResults.Ok(mapper.ToDtoWithSources(winner));
    }
}
