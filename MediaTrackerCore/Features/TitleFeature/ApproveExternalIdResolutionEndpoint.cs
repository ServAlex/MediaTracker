using FastEndpoints;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.Features.ExternalIdFeature;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed record ApproveExternalIdResolutionRequest
{
	public Guid Id { get; init; }

	[FromBody] public required ApproveExternalIdsDto Body { get; init; }
}

public sealed class ApproveExternalIdResolutionEndpoint(ExternalIdApproval approval)
	: Endpoint<ApproveExternalIdResolutionRequest, Results<Ok<ApproveExternalIdsResultDto>, NotFound, Conflict<string>>>
{
	public override void Configure()
	{
		Post("{id:guid}/approve-external-id-resolution");
		Group<TitlesGroup>();
	}

	public override async Task<Results<Ok<ApproveExternalIdsResultDto>, NotFound, Conflict<string>>> ExecuteAsync(
		ApproveExternalIdResolutionRequest req, CancellationToken ct)
	{
		var result = await approval.ApproveAsync(req.Id, req.Body.ApprovedBy, ct);

		return result.Outcome switch
		{
			ApprovalOutcome.NotFound => TypedResults.NotFound(),
			ApprovalOutcome.NothingToApprove => TypedResults.Conflict(
				$"Title has no provisional external id to approve (state: {result.State})."),
			_ => TypedResults.Ok(new ApproveExternalIdsResultDto(req.Id, result.MergedInto))
		};
	}
}
