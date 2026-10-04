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

		await using (var db = core.NewContext())
		{
			db.Titles.Add(new Title { Id = Guid.NewGuid(), Name = "Unresolved one" });
			db.Titles.Add(new Title { Id = Guid.NewGuid(), Name = "Guessed one", ExternalIds = new ExternalIds { State = ResolutionState.Provisional } });
			db.BackgroundJobs.AddRange(
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Pending),
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Pending, attempts: 2),
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Running, attempts: 1),
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Failed, attempts: 5),
				Job(BackgroundJobKind.ResolveExternalIds, BackgroundJobState.Succeeded, attempts: 1),
				Job(BackgroundJobKind.DetectDuplicates, BackgroundJobState.Pending));
			await db.SaveChangesAsync();
		}

		var after = await StatusAsync();

		Assert.Equal(2, after.Titles - before.Titles);
		Assert.Equal((1, 1), (after.ExternalIds.Unresolved - before.ExternalIds.Unresolved, after.ExternalIds.Provisional - before.ExternalIds.Provisional));
		Assert.Equal(new JobCountsDto(2, 1, 1, 1), Minus(after.ExternalIdLookups, before.ExternalIdLookups));
		Assert.Equal(new JobCountsDto(1, 0, 0, 0), Minus(after.DuplicateDetection, before.DuplicateDetection));
	}

	private async Task<CoreStatusDto> StatusAsync() =>
		(await core.Client.GetFromJsonAsync<CoreStatusDto>("/status", CoreFixture.Json))!;

	private static JobCountsDto Minus(JobCountsDto a, JobCountsDto b) =>
		new(a.Queued - b.Queued, a.Retrying - b.Retrying, a.Running - b.Running, a.Failed - b.Failed);

	private static BackgroundJob Job(BackgroundJobKind kind, BackgroundJobState state, int attempts = 0) => new()
	{
		Id = Guid.NewGuid(),
		Kind = kind,
		TargetId = Guid.NewGuid(),
		State = state,
		Attempts = attempts,
		NextAttemptAt = DateTime.UtcNow.AddHours(1),
		HeartbeatAt = state == BackgroundJobState.Running ? DateTime.UtcNow : null,
		CreatedAt = DateTime.UtcNow
	};
}
