using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleSourceFeature;

public static class TitleSourceEndpoints
{
    extension(RouteGroupBuilder group)
    {
        public RouteGroupBuilder MapTitleSourceListEndpoints()
        {
            group.MapGet("/", GetAllForTitle);
            group.MapPost("/", Create);
            return group;
        }

        public RouteGroupBuilder MapTitleSourceItemEndpoints()
        {
            group.MapGet("/{sourceId:guid}", GetById);
            group.MapPut("/{sourceId:guid}", Update);
            group.MapDelete("/{sourceId:guid}", Delete);
            group.MapPost("/{sourceId:guid}/promote", Promote);
            group.MapPost("/{sourceId:guid}/parsed", SetParsed);
            return group;
        }
    }

    public static void AddTitleSourceServices(this IServiceCollection services)
    {
        services.AddScoped<TitleSourceMapper>();
    }

    private static async Task<Ok<List<TitleSourceDto>>> GetAllForTitle(
        Guid titleId, 
        CoreContext db, 
        TitleSourceMapper mapper, 
        CancellationToken ct)
    {
        var sources = await db.TitleSources
            .AsNoTracking()
            .Where(s => s.TitleId == titleId)
            .ToListAsync(ct);

        return TypedResults.Ok(sources.Select(mapper.ToDto).ToList());
    }

    private static async Task<Results<Ok<TitleSourceDto>, NotFound>> GetById(
        Guid sourceId, 
        CoreContext db, 
        TitleSourceMapper mapper, 
        CancellationToken ct)
    {
        var source = await db.TitleSources
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == sourceId, ct);

        return source is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(mapper.ToDto(source) with { PostText = source.PostText });
    }

    /// <summary>Replaces what the last parse of the post gave, keeping everything else.</summary>
    private static async Task<Results<NoContent, NotFound>> SetParsed(
        Guid sourceId,
        ParsedSourceDto dto,
        CoreContext db,
        IBackgroundJobQueue queue,
        CancellationToken ct)
    {
        var titleId = await db.TitleSources.Where(s => s.Id == sourceId).Select(s => (Guid?)s.TitleId).FirstOrDefaultAsync(ct);
        if (titleId is null) return TypedResults.NotFound();

        await db.TitleSources
            .Where(s => s.Id == sourceId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(s => s.Names, dto.Names)
                .SetProperty(s => s.ParsedSeason, dto.ParsedSeason)
                .SetProperty(s => s.Year, dto.Year)
                .SetProperty(s => s.Tags, dto.Tags), ct);

        await MatchingInputChanged.FollowUpAsync(db, queue, titleId.Value, ct);

        return TypedResults.NoContent();
    }

    private static async Task<Results<Created<TitleSourceDto>, NotFound>> Create(
        Guid titleId, 
        CreateTitleSourceDto dto, 
        CoreContext db, 
        TitleSourceMapper mapper, 
        IBackgroundJobQueue queue,
        CancellationToken ct)
    {
        var titleExists = await db.Titles.AnyAsync(t => t.Id == titleId, ct);
        if (!titleExists) return TypedResults.NotFound();

        var hasExistingSources = await db.TitleSources.AnyAsync(s => s.TitleId == titleId, ct);

        var entity = mapper.ToEntity(dto);
        entity.Id = Guid.NewGuid();
        entity.TitleId = titleId;
        entity.RegisteredDate = DateTime.UtcNow;
        entity.IsPrimary = !hasExistingSources; // first source for a title is always primary

        db.TitleSources.Add(entity);
        await db.SaveChangesAsync(ct);
        
        await MatchingInputChanged.FollowUpAsync(db, queue, titleId, ct);

        return TypedResults.Created($"/title-sources/{entity.Id}", mapper.ToDto(entity));
    }

    private static async Task<Results<NoContent, NotFound>> Update(
        Guid sourceId, 
        UpdateTitleSourceDto dto, 
        CoreContext db, 
        TitleSourceMapper mapper, 
        IBackgroundJobQueue queue,
        CancellationToken ct)
    {
        var entity = await db.TitleSources.FirstOrDefaultAsync(s => s.Id == sourceId, ct);
        if (entity is null) return TypedResults.NotFound();

        List<string> tagsBefore = [.. entity.Tags];
        mapper.UpdateEntity(dto, entity);
        await db.SaveChangesAsync(ct);

        // Tags are the only field here that matching reads.
        if (!tagsBefore.SequenceEqual(entity.Tags, StringComparer.Ordinal))
            await MatchingInputChanged.FollowUpAsync(db, queue, entity.TitleId, ct);

        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid sourceId, 
        CoreContext db, 
        CancellationToken ct)
    {
        var entity = await db.TitleSources.FirstOrDefaultAsync(s => s.Id == sourceId, ct);
        if (entity is null) return TypedResults.NotFound();

        db.TitleSources.Remove(entity);
        await db.SaveChangesAsync(ct);

        if (entity.IsPrimary)
        {
            var nextPrimary = await db.TitleSources
                .Where(s => s.TitleId == entity.TitleId)
                .OrderBy(s => s.RegisteredDate)
                .FirstOrDefaultAsync(ct);

            if (nextPrimary is not null)
            {
                nextPrimary.IsPrimary = true;
                await db.SaveChangesAsync(ct);
            }
        }

        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<TitleSourceDto>, NotFound>> Promote(
        Guid sourceId, 
        CoreContext db, 
        TitleSourceMapper mapper, 
        CancellationToken ct)
    {
        var entity = await db.TitleSources.FirstOrDefaultAsync(s => s.Id == sourceId, ct);
        if (entity is null) return TypedResults.NotFound();

        if (entity.IsPrimary) return TypedResults.Ok(mapper.ToDto(entity));
        
        await db.TitleSources
            .Where(s => s.TitleId == entity.TitleId && s.Id != sourceId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsPrimary, false), ct);

        entity.IsPrimary = true;
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(mapper.ToDto(entity));
    }
}