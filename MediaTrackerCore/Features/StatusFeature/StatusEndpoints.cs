using MediaTrackerContracts.Status;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.StatusFeature;

/// <summary>For watching a large batch of forwards work its way through.</summary>
public static class StatusEndpoints
{
	public static RouteGroupBuilder MapStatusEndpoints(this RouteGroupBuilder group)
	{
		group.MapGet("/", GetStatus);
		return group;
	}

	private static async Task<Ok<CoreStatusDto>> GetStatus(CoreContext db, CancellationToken ct)
	{
		var idStates = await db.Titles
			.GroupBy(t => t.ExternalIds.State)
			.Select(g => new { State = g.Key, Count = g.Count() })
			.ToDictionaryAsync(g => g.State, g => g.Count, ct);

		// Succeeded jobs are history, and so is a failure once a later run did the work or its title
		// is gone; otherwise failures pile up forever and the count stops meaning anything.
		var jobs = await db.BackgroundJobs
			.Where(j => j.State != BackgroundJobState.Succeeded)
			.Where(j => j.State != BackgroundJobState.Failed
			            || (!db.BackgroundJobs.Any(later => later.Kind == j.Kind
			                                                && later.TargetId == j.TargetId
			                                                && later.State == BackgroundJobState.Succeeded
			                                                && later.CompletedAt > j.CompletedAt)
			                && (j.TargetId == null || db.Titles.Any(t => t.Id == j.TargetId))))
			.GroupBy(j => new { j.Kind, j.State, Retry = j.Attempts > 0 })
			.Select(g => new { g.Key.Kind, g.Key.State, g.Key.Retry, Count = g.Count() })
			.ToListAsync(ct);

		JobCountsDto Of(BackgroundJobKind kind)
		{
			int Count(BackgroundJobState state, bool? retry = null) =>
				jobs.Where(j => j.Kind == kind && j.State == state && (retry is null || j.Retry == retry)).Sum(j => j.Count);

			return new JobCountsDto(
				Count(BackgroundJobState.Pending),
				Count(BackgroundJobState.Pending, retry: true),
				Count(BackgroundJobState.Running),
				Count(BackgroundJobState.Failed));
		}

		return TypedResults.Ok(new CoreStatusDto(
			idStates.Values.Sum(),
			new ExternalIdStateCountsDto(
				idStates.GetValueOrDefault(ResolutionState.Unresolved),
				idStates.GetValueOrDefault(ResolutionState.Provisional),
				idStates.GetValueOrDefault(ResolutionState.Approved),
				idStates.GetValueOrDefault(ResolutionState.NoMatch)),
			Of(BackgroundJobKind.ResolveExternalIds),
			Of(BackgroundJobKind.DetectDuplicates)));
	}
}
