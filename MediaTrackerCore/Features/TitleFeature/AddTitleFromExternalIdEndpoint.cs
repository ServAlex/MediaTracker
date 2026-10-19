using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.ExternalIdFeature;
using MediaTrackerCore.Features.ExternalIdFeature.ArmServer;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

/// <summary>
/// A title for an entry someone named by its AniList, MAL or AniDB id. Approved at once, as a
/// typed id is; an entry another title already has approved is that title, so nothing is added.
/// </summary>
/// <remarks>
/// A title holding the entry only provisionally does not count: that guess may be wrong, and if
/// it is right, duplicate detection pairs the two on the shared id.
/// </remarks>
public sealed class AddTitleFromExternalIdEndpoint(
	CoreContext db,
	IArmServerApi armServer,
	IExternalIdResolver resolver,
	ExternalIdApproval approval) : Endpoint<AddTitleFromExternalIdDto, Results<Ok<AddedTitleDto>, BadRequest<string>>>
{
	public override void Configure()
	{
		Post("from-external-id");
		Group<TitlesGroup>();
	}

	public override async Task<Results<Ok<AddedTitleDto>, BadRequest<string>>> ExecuteAsync(
		AddTitleFromExternalIdDto dto, CancellationToken ct)
	{
		var aniListId = await armServer.AniListIdOfAsync(dto.Source, dto.Id, ct);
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
}
