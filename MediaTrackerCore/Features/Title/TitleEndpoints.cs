using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.Title;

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
		services.AddScoped<TitleMapper>();
	}
	
	private static async Task<Ok<List<TitleDto>>> GetAll(
		CoreContext dbContext, 
		TitleMapper mapper, 
		CancellationToken cancellationToken)
	{
		var titles = await dbContext.Titles.AsNoTracking().ToListAsync(cancellationToken);
		return TypedResults.Ok(titles.Select(mapper.ToDto).ToList());
	}

	private static async Task<Results<Ok<TitleDto>, NotFound>> GetById(
		Guid id, 
		CoreContext dbContext, 
		TitleMapper mapper, 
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
	
	private static async Task<Results<NoContent, NotFound>> Delete(
		Guid id, 
		CoreContext dbContext, 
		CancellationToken cancellationToken)
	{
		var rows = await dbContext.Titles.Where(t => t.Id == id).ExecuteDeleteAsync(cancellationToken);
		return rows == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
	}
}