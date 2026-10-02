using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class VerdictEndpointTests(CoreFixture core)
{
	[Fact]
	public async Task Lists_a_titles_not_duplicate_verdicts_whose_titles_exist()
	{
		var title = await AddTitleAsync("Subject");
		var other = await AddTitleAsync("Other");
		var unrelated = await AddTitleAsync("Unrelated");
		var listedOne = await AddVerdictAsync(title.Id, other.Id, MatchVerdict.NotDuplicate);
		var duplicate = await AddVerdictAsync(title.Id, unrelated.Id, MatchVerdict.Duplicate);
		var dangling = await AddVerdictAsync(title.Id, Guid.NewGuid(), MatchVerdict.NotDuplicate);
		var elsewhere = await AddVerdictAsync(other.Id, unrelated.Id, MatchVerdict.NotDuplicate);

		var listed = (await core.Client.GetFromJsonAsync<List<VerdictDto>>($"/duplicates/verdicts?titleId={title.Id}", CoreFixture.Json))!;

		var verdict = Assert.Single(listed);
		Assert.Equal(listedOne.Id, verdict.Id);
		Assert.Equal(["Other", "Subject"], new[] { verdict.TitleA.Name, verdict.TitleB.Name }.Order());
		Assert.Equal(25, verdict.ScoreAtDecision);
		Assert.DoesNotContain(listed, v => v.Id == duplicate.Id || v.Id == dangling.Id || v.Id == elsewhere.Id);
	}

	[Fact]
	public async Task Invalidating_removes_the_verdict_and_queues_detection_for_both_titles()
	{
		var left = await AddTitleAsync("Left");
		var right = await AddTitleAsync("Right");
		var verdict = await AddVerdictAsync(left.Id, right.Id, MatchVerdict.NotDuplicate);

		var response = await core.Client.DeleteAsync($"/duplicates/verdicts/{verdict.Id}");
		var again = await core.Client.DeleteAsync($"/duplicates/verdicts/{verdict.Id}");

		Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.NotFound], new[] { response.StatusCode, again.StatusCode });
		await using var db = core.NewContext();
		Assert.False(await db.TitleMatchVerdicts.AnyAsync(v => v.Id == verdict.Id));
		var queued = await db.BackgroundJobs
			.Where(j => j.Kind == BackgroundJobKind.DetectDuplicates && j.State == BackgroundJobState.Pending)
			.Select(j => j.TargetId)
			.ToListAsync();
		Assert.Contains(left.Id, queued);
		Assert.Contains(right.Id, queued);
	}

	private async Task<Title> AddTitleAsync(string name)
	{
		var title = new Title { Id = Guid.NewGuid(), Name = name };
		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title;
	}

	private async Task<TitleMatchVerdict> AddVerdictAsync(Guid x, Guid y, MatchVerdict kind)
	{
		var (a, b) = PairOrder.Of(x, y);
		var verdict = new TitleMatchVerdict
		{
			Id = Guid.NewGuid(), TitleAId = a, TitleBId = b, Verdict = kind,
			ScoreAtDecision = 25, DecidedAt = DateTime.UtcNow, DecidedBy = "test"
		};

		await using var db = core.NewContext();
		db.TitleMatchVerdicts.Add(verdict);
		await db.SaveChangesAsync();
		return verdict;
	}
}
