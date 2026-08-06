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
		group.MapDelete("/{id:guid}", Delete);
		return group;
	}

	public static void AddTitleServices(this IServiceCollection services)
	{
		services.AddScoped<TitleFeature.TitleMapper>();
	}
	
	static async Task<Ok<List<TitleDto>>> GetAll(
		string? query, 
		TitleStatus? status,
		CoreContext db, 
		TitleFeature.TitleMapper mapper, 
		CancellationToken ct)
	{
		var titlesQuery = db.Titles.AsNoTracking().AsQueryable();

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

		var titles = await titlesQuery.ToListAsync(ct);
		return TypedResults.Ok(titles.Select(mapper.ToDto).ToList());
	}

	private static async Task<Results<Ok<TitleDto>, NotFound>> GetById(
		Guid id, 
		CoreContext dbContext, 
		TitleFeature.TitleMapper mapper, 
		CancellationToken cancellationToken)
	{
		var title = await dbContext
			.Titles
			.AsNoTracking()
			.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
		return title is null
			? TypedResults.NotFound()
			: TypedResults.Ok(mapper.ToDto(title));
	}

	private static async Task<Created<TitleDto>> Create(
		CreateTitleDto dto, 
		CoreContext dbContext, 
		TitleFeature.TitleMapper mapper, 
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
		TitleFeature.TitleMapper mapper, 
		CancellationToken cancellationToken)
	{
		var entity = await dbContext.Titles.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
		if (entity is null) return TypedResults.NotFound();
		mapper.UpdateEntity(dto, entity);
		await dbContext.SaveChangesAsync(cancellationToken);
		return TypedResults.NoContent();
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