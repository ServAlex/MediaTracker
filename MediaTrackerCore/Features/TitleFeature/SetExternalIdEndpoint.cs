using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.ExternalIdFeature;
using MediaTrackerCore.Features.ExternalIdFeature.ArmServer;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record SetExternalIdRequest
{
	public Guid Id { get; init; }

	[FromBody] public required SetExternalIdDto Body { get; init; }
}

/// <summary>
/// Sets the entry a person chose by its AniList, MAL or AniDB id, for when resolution guessed
/// wrong or found nothing. Approved at once — a typed id is a checked one — so an id another
/// title already has approved merges the two, as approving does.
/// </summary>
public sealed class SetExternalIdEndpoint(
	CoreContext db,
	IArmServerApi armServer,
	IExternalIdResolver resolver,
	ExternalIdApproval approval)
	: Endpoint<SetExternalIdRequest, Results<Ok<ApproveExternalIdsResultDto>, NotFound, Conflict<string>, BadRequest<string>>>
{
	public override void Configure()
	{
		Post("{id:guid}/external-id");
		Group<TitlesGroup>();
	}

	public override async Task<Results<Ok<ApproveExternalIdsResultDto>, NotFound, Conflict<string>, BadRequest<string>>> ExecuteAsync(
		SetExternalIdRequest req, CancellationToken ct)
	{
		var state = await db.Titles
			.Where(t => t.Id == req.Id)
			.Select(t => (ResolutionState?)t.ExternalIds.State)
			.FirstOrDefaultAsync(ct);
		if (state is null) return TypedResults.NotFound();
		if (state == ResolutionState.Approved) return TypedResults.Conflict("The title's AniList id is already approved.");

		if (await armServer.AniListIdOfAsync(req.Body.Source, req.Body.Id, ct) is not { } aniListId)
			return TypedResults.BadRequest($"No AniList entry is known for {req.Body.Source} {req.Body.Id}.");

		if (!await resolver.SetAsync(req.Id, aniListId, ct))
			return TypedResults.BadRequest($"AniList has no entry {aniListId}.");

		var result = await approval.ApproveAsync(req.Id, req.Body.SetBy, ct);
		return result.Outcome == ApprovalOutcome.NotFound
			? TypedResults.NotFound()
			: TypedResults.Ok(new ApproveExternalIdsResultDto(req.Id, result.MergedInto));
	}
}
