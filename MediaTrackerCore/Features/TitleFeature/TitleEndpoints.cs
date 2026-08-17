using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public static class TitleEndpoints
{
	public static RouteGroupBuilder MapTitleEndpoints(this RouteGroupBuilder group)
	{
		group.MapGet("/", GetAll);
		group.MapGet("/{id:guid}", GetById);
		group.MapPost("/", Create);
		group.MapPut("/{id:guid}", Update);
		group.MapGet("/status-counts", GetStatusCounts);
		group.MapPost("/{id:guid}/status", SetStatus);
		group.MapDelete("/{id:guid}", Delete);
		return group;
	}

	public static void AddTitleServices(this IServiceCollection services)
	{
		services.AddScoped<TitleMapper>();
	}
	
	static async Task<Ok<List<TitleDto>>> GetAll(
		string? query, 
		TitleStatus? status,
		CoreContext db, 
		TitleMapper mapper, 
		CancellationToken ct)
	{
		var titlesQuery = db.Titles
			.AsNoTracking()
			.Include(t => t.Sources.Where(s => s.IsPrimary))
			.AsQueryable();

		if (status is not null)
		{
			titlesQuery = titlesQuery.Where(t => t.Status == status);
		}

		if (!string.IsNullOrWhiteSpace(query))
		{
			titlesQuery = titlesQuery.Where(t =>
				EF.Functions.ILike(t.Name, $"%{query}%") ||
				t.Tags.Any(tag => EF.Functions.ILike(tag, $"%{query}%")) ||
				t.Sources.Any(s => s.Tags.Any(tag => EF.Functions.ILike(tag, $"%{query}%"))));
		}

		var titles = await titlesQuery.Include(q => q.Sources).ToListAsync(ct);
		return TypedResults.Ok(titles.Select(t =>
		{
			var primary = t.Sources.FirstOrDefault(s => s.IsPrimary);
			return mapper.ToDto(t) with
			{
				MainSourceName = primary?.ReleaserName,
				MainSourceLink = primary?.Link
			};
		}).ToList());
	}

	private static async Task<Results<Ok<TitleDto>, NotFound>> GetById(
		Guid id, 
		CoreContext dbContext, 
		TitleMapper mapper, 
		CancellationToken cancellationToken)
	{
		var title = await dbContext
			.Titles
			.Include(t => t.Sources.Where(s => s.IsPrimary))
			.AsNoTracking()
			.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
		
		if (title is null) return TypedResults.NotFound();
		
		var primary = title.Sources.FirstOrDefault(s => s.IsPrimary);
		var dto = mapper.ToDto(title) with
		{
			MainSourceName = primary?.ReleaserName,
			MainSourceLink = primary?.Link
		};
		
		return TypedResults.Ok(dto);
	}

	private static async Task<Created<TitleDto>> Create(
		CreateTitleDto dto, 
		CoreContext dbContext, 
		TitleMapper mapper, 
		CancellationToken cancellationToken)
	{
		var entity = mapper.ToEntity(dto);
		entity.Id = Guid.NewGuid();
		dbContext.Titles.Add(entity);
		await dbContext.SaveChangesAsync(cancellationToken);
		var result = mapper.ToDto(entity);
		return TypedResults.Created($"/titles/{entity.Id}", result);
	}
	
	private static async Task<Results<NoContent, NotFound>> Update(
		Guid id, 
		UpdateTitleDto dto, 
		CoreContext dbContext, 
		TitleMapper mapper, 
		CancellationToken cancellationToken)
	{
		var entity = await dbContext.Titles.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
		if (entity is null) return TypedResults.NotFound();
		mapper.UpdateEntity(dto, entity);
		await dbContext.SaveChangesAsync(cancellationToken);
		return TypedResults.NoContent();
	}
	
	private static async Task<Ok<List<TitleStatusCountDto>>> GetStatusCounts(CoreContext db, CancellationToken ct)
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
	
	private static async Task<Results<NoContent, NotFound>> SetStatus(
		Guid id, 
		SetTitleStatusDto dto, 
		CoreContext db, 
		CancellationToken ct)
	{
		var rows = await db.Titles
			.Where(t => t.Id == id)
			.ExecuteUpdateAsync(t => t.SetProperty(x => x.Status, dto.Status), ct);

		return rows == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
	}
	
	private static async Task<Results<NoContent, NotFound>> Delete(
		Guid id, 
		CoreContext dbContext, 
		CancellationToken cancellationToken)
	{
		var rows = await dbContext.Titles.Where(t => t.Id == id).ExecuteDeleteAsync(cancellationToken);
		return rows == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
	}
}