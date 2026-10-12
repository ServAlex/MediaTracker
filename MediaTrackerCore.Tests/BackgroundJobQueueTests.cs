using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class BackgroundJobQueueTests(CoreFixture core)
{
	[Fact]
	public async Task A_second_enqueue_for_a_pending_target_adds_nothing()
	{
		var target = Guid.NewGuid();

		var first = await EnqueueAsync(target);
		var second = await EnqueueAsync(target);

		Assert.NotNull(first);
		Assert.Null(second);
		Assert.Single(await JobsAsync(target));
	}

	[Fact]
	public async Task A_second_enqueue_for_a_running_target_asks_for_a_rerun()
	{
		var target = Guid.NewGuid();
		var job = await EnqueueAsync(target);
		await using (var db = core.NewContext())
			await db.BackgroundJobs.Where(j => j.Id == job!.Id)
				.ExecuteUpdateAsync(set => set.SetProperty(j => j.State, BackgroundJobState.Running));

		Assert.Null(await EnqueueAsync(target));

		var running = Assert.Single(await JobsAsync(target));
		Assert.True(running.RequeueRequested);
	}

	[Fact]
	public async Task A_finished_job_does_not_block_the_next()
	{
		var target = Guid.NewGuid();
		var job = await EnqueueAsync(target);
		await using (var db = core.NewContext())
			await db.BackgroundJobs.Where(j => j.Id == job!.Id)
				.ExecuteUpdateAsync(set => set.SetProperty(j => j.State, BackgroundJobState.Succeeded));

		Assert.NotNull(await EnqueueAsync(target));
		Assert.Equal(2, (await JobsAsync(target)).Count);
	}

	private async Task<BackgroundJob?> EnqueueAsync(Guid target)
	{
		using var scope = core.Services.CreateScope();
		var queue = scope.ServiceProvider.GetRequiredService<IBackgroundJobQueue>();
		return await queue.EnqueueAsync(BackgroundJobKind.DetectDuplicates, target);
	}

	private async Task<List<BackgroundJob>> JobsAsync(Guid target)
	{
		await using var db = core.NewContext();
		return await db.BackgroundJobs.AsNoTracking().Where(j => j.TargetId == target).ToListAsync();
	}
}
