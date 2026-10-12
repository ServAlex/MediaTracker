using System.Net.Http.Json;
using MediaTrackerContracts.Status;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Tests.Infrastructure;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class StatusTests(CoreFixture core)
{
	[Fact]
	public async Task Counts_titles_by_id_state_and_unfinished_jobs_by_kind()
	{
		var before = await StatusAsync();
		var owed = Guid.NewGuid();
		var redone = Guid.NewGuid();

		await using (var db = core.NewContext())
		{
			db.Titles.Add(new Title { Id = owed, Name = "Unresolved one" });
			db.Titles.Add(new Title { Id = redone, Name = "Redone one", ExternalIds = new ExternalIds { State = ResolutionState.NoMatch } });
			db.Titles.Add(new Title { Id = Guid.NewGuid(), Name = "Guessed one", ExternalIds = new ExternalIds { State = ResolutionState.Provisional } });
			db.BackgroundJobs.AddRange(
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Pending),
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Pending, attempts: 2),
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Running, attempts: 1),
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Failed, attempts: 5, target: owed, completed: -2),
				// a failure a later run made good, and one whose title is gone: neither is owed
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Failed, attempts: 5, target: redone, completed: -2),
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Succeeded, attempts: 1, target: redone, completed: -1),
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Failed, attempts: 5, completed: -2),
				Job(BackgroundJobKind.DetectDuplicates, BackgroundJobState.Pending));
			await db.SaveChangesAsync();
		}

		var after = await StatusAsync();

		Assert.Equal(3, after.Titles - before.Titles);
		Assert.Equal((1, 1, 1), (after.ExternalIds.Unresolved - before.ExternalIds.Unresolved,
			after.ExternalIds.Provisional - before.ExternalIds.Provisional, after.ExternalIds.NoMatch - before.ExternalIds.NoMatch));
		Assert.Equal(new JobCountsDto(2, 1, 1, 1), Minus(after.ExternalIdLookups, before.ExternalIdLookups));
		Assert.Equal(new JobCountsDto(1, 0, 0, 0), Minus(after.DuplicateDetection, before.DuplicateDetection));
	}

	private async Task<CoreStatusDto> StatusAsync() =>
		(await core.Client.GetFromJsonAsync<CoreStatusDto>("/status", CoreFixture.Json))!;

	private static JobCountsDto Minus(JobCountsDto a, JobCountsDto b) =>
		new(a.Queued - b.Queued, a.Retrying - b.Retrying, a.Running - b.Running, a.Failed - b.Failed);

	/// <param name="completed">Hours from now it finished, for a finished one.</param>
	private static BackgroundJob Job(
		BackgroundJobKind kind, BackgroundJobState state, int attempts = 0, Guid? target = null, int? completed = null) => new()
		{
			Id = Guid.NewGuid(),
			Kind = kind,
			TargetId = target ?? Guid.NewGuid(),
			CompletedAt = completed is { } hours ? DateTime.UtcNow.AddHours(hours) : null,
			State = state,
			Attempts = attempts,
			NextAttemptAt = DateTime.UtcNow.AddHours(1),
			HeartbeatAt = state == BackgroundJobState.Running ? DateTime.UtcNow : null,
			CreatedAt = DateTime.UtcNow
		};
}
