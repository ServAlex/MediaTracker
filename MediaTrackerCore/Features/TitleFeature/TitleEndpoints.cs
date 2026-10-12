using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Features.ExternalIdFeature;
using MediaTrackerCore.Features.ExternalIdFeature.ArmServer;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Infrastructure.Matching;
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
		group.MapPost("/from-external-id", AddFromExternalId);
		group.MapPut("/{id:guid}", Update);
		group.MapGet("/status-counts", GetStatusCounts);
		group.MapGet("/tags", GetTags);
		group.MapGet("/same-release", FindSameRelease);
		group.MapPost("/{id:guid}/status", SetStatus);
		group.MapPost("/{id:guid}/name", Rename);
		group.MapPost("/{id:guid}/tags", AddTag);
		group.MapDelete("/{id:guid}/tags", RemoveTag);
		group.MapDelete("/{id:guid}", Delete);
		group.MapPost("/{id:guid}/retry-external-id-resolution", RetryExternalIdResolution);
		group.MapPost("/{id:guid}/approve-external-id-resolution", ApproveExternalIdResolution);
		group.MapPost("/{id:guid}/external-id", SetExternalId);
		return group;
	}

	public static void AddTitleServices(this IServiceCollection services)
	{
		services.AddScoped<TitleMapper>();
	}
	
	static async Task<Ok<List<TitleDto>>> GetAll(
		string? query, 
		TitleStatus? status,
		ResolutionState? externalIdState,
		CoreContext db, 
		TitleMapper mapper, 
		CancellationToken ct)
	{
		var titlesQuery = db.Titles
			.AsNoTracking()
			.Include(t => t.Sources)
			.AsQueryable();

		if (status is not null)
		{
			titlesQuery = titlesQuery.Where(t => t.Status == status);
		}

		if (externalIdState is not null)
		{
			titlesQuery = titlesQuery.Where(t => t.ExternalIds.State == externalIdState);
		}

		if (!string.IsNullOrWhiteSpace(query))
		{
			titlesQuery = titlesQuery.Where(TitleSearch.Matching(query));
		}

		var titles = await titlesQuery.ToListAsync(ct);
		return TypedResults.Ok(titles.Select(mapper.ToDtoWithSources).ToList());
	}

	private static async Task<Results<Ok<TitleDto>, NotFound>> GetById(
		Guid id, 
		CoreContext dbContext, 
		TitleMapper mapper, 
		CancellationToken cancellationToken)
	{
		var title = await dbContext
			.Titles
			// All sources, not just the primary: AggregatedNames is built from every one.
			.Include(t => t.Sources)
			.AsNoTracking()
			.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
		
		if (title is null) return TypedResults.NotFound();

		var dto = mapper.ToDtoWithSources(title);
		var lookup = await ExternalIdLookupAsync(dbContext, id, cancellationToken);
		return TypedResults.Ok(dto with { ExternalIds = dto.ExternalIds! with { Lookup = lookup } });
	}

	/// <summary>The title's latest resolution job, unless it succeeded.</summary>
	private static async Task<ExternalIdLookupDto?> ExternalIdLookupAsync(CoreContext db, Guid titleId, CancellationToken ct)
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

	/// <summary>
	/// Titles a forwarded release already belongs to: one of its names on the title after
	/// normalization, and the same season. Coarse — differently translated names do not meet here.
	/// </summary>
	private static async Task<Ok<List<TitleDto>>> FindSameRelease(
		string[] names,
		int season,
		CoreContext db,
		TitleMapper mapper,
		CancellationToken ct)
	{
		var wanted = names
			.Select(NameNormalizer.NormalizeCompact)
			.Where(n => n.Length > 0)
			.ToHashSet();

		// In memory: normalization cannot run in SQL, and the whole table is small.
		var titles = await db.Titles
			.AsNoTracking()
			.Include(t => t.Sources)
			.ToListAsync(ct);

		return TypedResults.Ok(titles
			.Where(t => t.AggregatedNames.Any(n => wanted.Contains(NameNormalizer.NormalizeCompact(n))))
			// Names never carry a season, so a sequel shares its names with the first season.
			.Where(t => t.Sources.Select(s => s.ParsedSeason).DefaultIfEmpty(1).Max() == season)
			.Select(mapper.ToDtoWithSources)
			.ToList());
	}

	private static async Task<Created<TitleDto>> Create(
		CreateTitleDto dto, 
		CoreContext dbContext, 
		TitleMapper mapper, 
		IBackgroundJobQueue queue, 
		CancellationToken ct)
	{
		var entity = mapper.ToEntity(dto);
		entity.Id = Guid.NewGuid();
		entity.CreatedAt = DateTime.UtcNow;
		
		for (var i = 0; i < dto.Sources.Count; i++)
		{
			var source = dto.Sources[i];
 
			entity.Sources.Add(new TitleSource
			{
				IsPrimary = i == 0,
				Names = [.. source.Names],
				ParsedSeason = source.ParsedSeason,
				Year = source.Year,
				Tags = [.. source.Tags ?? []],
				Link = source.Link,
				ReleaserName = source.ReleaserName,
				ChannelId = source.ChannelId,
				RegisteredDate = DateTime.UtcNow,
				OriginalDate = source.OriginalDate,
				PostText = source.PostText
			});
		}
		
		dbContext.Titles.Add(entity);
		await dbContext.SaveChangesAsync(ct);
		
		await queue.EnqueueAsync(BackgroundJobKind.ResolveExternalIds, entity.Id, ct);
		
		var result = mapper.ToDtoWithSources(entity);
		return TypedResults.Created($"/titles/{entity.Id}", result);
	}
	
	/// <summary>
	/// A title for an entry someone named by its AniList, MAL or AniDB id. Approved at once, as a
	/// typed id is; an entry another title already has approved is that title, so nothing is added.
	/// </summary>
	/// <remarks>
	/// A title holding the entry only provisionally does not count: that guess may be wrong, and if
	/// it is right, duplicate detection pairs the two on the shared id.
	/// </remarks>
	private static async Task<Results<Ok<AddedTitleDto>, BadRequest<string>>> AddFromExternalId(
		AddTitleFromExternalIdDto dto,
		CoreContext db,
		IArmServerApi armServer,
		IExternalIdResolver resolver,
		ExternalIdApproval approval,
		CancellationToken ct)
	{
		var aniListId = await AniListIdOf(dto.Source, dto.Id, armServer, ct);
		if (aniListId is null) return TypedResults.BadRequest($"No AniList entry is known for {dto.Source} {dto.Id}.");

		var holder = await db.Titles
			.Where(t => t.ExternalIds.AniListId == aniListId && t.ExternalIds.State == ResolutionState.Approved)
			.Select(t => (Guid?)t.Id)
			.FirstOrDefaultAsync(ct);
		if (holder is { } existing) return TypedResults.Ok(new AddedTitleDto(existing, AlreadyTracked: true));

		if (await resolver.AddAsync(aniListId.Value, ct) is not { } id)
			return TypedResults.BadRequest($"AniList has no entry {aniListId}.");

		// Approval catches a holder approved since the check above, and merges into it.
		var result = await approval.ApproveAsync(id, dto.AddedBy, ct);
		return TypedResults.Ok(new AddedTitleDto(result.MergedInto ?? id, AlreadyTracked: result.MergedInto is not null));
	}

	private static async Task<Results<NoContent, NotFound>> Update(
		Guid id, 
		UpdateTitleDto dto, 
		CoreContext dbContext, 
		TitleMapper mapper, 
		IBackgroundJobQueue queue,
		CancellationToken ct)
	{
		var entity = await dbContext.Titles
			.Include(title => title.ExternalIds)
			.FirstOrDefaultAsync(t => t.Id == id, ct);
		if (entity is null) return TypedResults.NotFound();
		
		var namesChanged =
			!string.Equals(entity.Name, dto.Name, StringComparison.Ordinal) ||
			(dto.AlternativeNames is not null && !entity.AlternativeNames.SequenceEqual(dto.AlternativeNames, StringComparer.Ordinal));	
		
		mapper.UpdateEntity(dto, entity);
		await dbContext.SaveChangesAsync(ct);
		
		if (namesChanged)
			await MatchingInputChanged.FollowUpAsync(dbContext, queue, entity.Id, ct);
		
		return TypedResults.NoContent();
	}
	
	// Rename and the tag edits write one column each, so a job changing another meanwhile keeps its write.
	private static async Task<Results<NoContent, NotFound>> Rename(
		Guid id,
		RenameTitleDto dto,
		CoreContext db,
		IBackgroundJobQueue queue,
		CancellationToken ct)
	{
		var rows = await db.Titles
			.Where(t => t.Id == id && t.Name != dto.Name)
			.ExecuteUpdateAsync(t => t.SetProperty(x => x.Name, dto.Name), ct);

		if (rows > 0)
			await MatchingInputChanged.FollowUpAsync(db, queue, id, ct);

		return rows > 0 || await db.Titles.AnyAsync(t => t.Id == id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
	}

	/// <summary>A tag the title has in any case is not added again.</summary>
	private static async Task<Results<NoContent, NotFound>> AddTag(Guid id, TitleTagDto dto, CoreContext db, CancellationToken ct)
	{
		// Appended in SQL rather than read and written back, so two edits at once both land.
		var rows = await db.Database.ExecuteSqlInterpolatedAsync($"""
			UPDATE "Titles" SET "Tags" = array_append("Tags", {dto.Tag})
			WHERE "Id" = {id} AND NOT EXISTS (SELECT 1 FROM unnest("Tags") t WHERE lower(t) = lower({dto.Tag}))
			""", ct);

		return rows > 0 || await db.Titles.AnyAsync(t => t.Id == id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
	}

	private static async Task<Results<NoContent, NotFound>> RemoveTag(Guid id, string tag, CoreContext db, CancellationToken ct)
	{
		var rows = await db.Database.ExecuteSqlInterpolatedAsync(
			$"""UPDATE "Titles" SET "Tags" = array_remove("Tags", {tag}) WHERE "Id" = {id}""", ct);

		return rows > 0 ? TypedResults.NoContent() : TypedResults.NotFound();
	}

	/// <summary>Curated tags first, then the ones release teams used, each containing the query.</summary>
	private static async Task<Ok<List<string>>> GetTags(string? query, CoreContext db, CancellationToken ct)
	{
		var curated = await db.Titles.SelectMany(t => t.Tags).Distinct().ToListAsync(ct);
		var fromSources = await db.TitleSources.SelectMany(s => s.Tags).Distinct().ToListAsync(ct);

		var tags = curated.Order(StringComparer.OrdinalIgnoreCase)
			.Concat(fromSources.Order(StringComparer.OrdinalIgnoreCase))
			.Where(tag => string.IsNullOrEmpty(query) || tag.Contains(query, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList();

		return TypedResults.Ok(tags);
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
	
	// For a title stuck at NoMatch after the user has edited things, or when the model or scoring
	// weights have changed. Idempotent: enqueue dedupe means pressing it twice does nothing.
	private static async Task<Results<Accepted, NotFound, Conflict<string>>> RetryExternalIdResolution(
		Guid id,
		CoreContext context,
		IBackgroundJobQueue queue,
		CancellationToken ct)
	{
		var title = await context
			.Titles
			.Include(title => title.ExternalIds)
			.FirstOrDefaultAsync(t => t.Id == id, ct);
		if (title is null) return TypedResults.NotFound();

		if (title.ExternalIds.State == ResolutionState.Approved)
			return TypedResults.Conflict("Title already has an approved external id.");

		await queue.EnqueueAsync(BackgroundJobKind.ResolveExternalIds, id, ct);

		// Null means one was already queued, which is a success from the caller's point of view.
		return TypedResults.Accepted($"/titles/{id}");
	}

	private static async Task<Results<Ok<ApproveExternalIdsResultDto>, NotFound, Conflict<string>>> ApproveExternalIdResolution(
		Guid id,
		ApproveExternalIdsDto dto,
		ExternalIdApproval approval,
		CancellationToken ct)
	{
		var result = await approval.ApproveAsync(id, dto.ApprovedBy, ct);

		return result.Outcome switch
		{
			ApprovalOutcome.NotFound => TypedResults.NotFound(),
			ApprovalOutcome.NothingToApprove => TypedResults.Conflict(
				$"Title has no provisional external id to approve (state: {result.State})."),
			_ => TypedResults.Ok(new ApproveExternalIdsResultDto(id, result.MergedInto))
		};
	}

	/// <summary>
	/// Sets the entry a person chose by its AniList, MAL or AniDB id, for when resolution guessed
	/// wrong or found nothing. Approved at once — a typed id is a checked one — so an id another
	/// title already has approved merges the two, as approving does.
	/// </summary>
	private static async Task<Results<Ok<ApproveExternalIdsResultDto>, NotFound, Conflict<string>, BadRequest<string>>> SetExternalId(
		Guid id,
		SetExternalIdDto dto,
		CoreContext db,
		IArmServerApi armServer,
		IExternalIdResolver resolver,
		ExternalIdApproval approval,
		CancellationToken ct)
	{
		var state = await db.Titles
			.Where(t => t.Id == id)
			.Select(t => (ResolutionState?)t.ExternalIds.State)
			.FirstOrDefaultAsync(ct);
		if (state is null) return TypedResults.NotFound();
		if (state == ResolutionState.Approved) return TypedResults.Conflict("The title's AniList id is already approved.");

		if (await AniListIdOf(dto.Source, dto.Id, armServer, ct) is not { } aniListId)
			return TypedResults.BadRequest($"No AniList entry is known for {dto.Source} {dto.Id}.");

		if (!await resolver.SetAsync(id, aniListId, ct))
			return TypedResults.BadRequest($"AniList has no entry {aniListId}.");

		var result = await approval.ApproveAsync(id, dto.SetBy, ct);
		return result.Outcome == ApprovalOutcome.NotFound
			? TypedResults.NotFound()
			: TypedResults.Ok(new ApproveExternalIdsResultDto(id, result.MergedInto));
	}

	// AniDB and MAL ids reach AniList through arm-server, as cross-mapping does the other way.
	private static async Task<int?> AniListIdOf(ExternalIdSource source, int id, IArmServerApi armServer, CancellationToken ct) =>
		source switch
		{
			ExternalIdSource.AniList => id,
			ExternalIdSource.MyAnimeList => (await armServer.GetIdsAsync("myanimelist", id, ct))?.AniList,
			_ => (await armServer.GetIdsAsync("anidb", id, ct))?.AniList
		};
}
