using System.Net.Http.Json;
using MediaTrackerContracts.Duplicates;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class DuplicateEndpointTests(CoreFixture core)
{
	[Fact]
	public async Task Lists_pending_pairs_with_both_names_and_the_evidence()
	{
		var pending = await AddCandidateAsync(MatchCandidateState.Pending);
		var resolved = await AddCandidateAsync(MatchCandidateState.Resolved);

		var listed = await core.Client.GetFromJsonAsync<List<DuplicateCandidateDto>>("/duplicates", CoreFixture.Json);

		var candidate = Assert.Single(listed!, c => c.Id == pending.Id);
		Assert.DoesNotContain(listed!, c => c.Id == resolved.Id);
		Assert.Equal([pending.TitleAId, pending.TitleBId], [candidate.TitleA.Id, candidate.TitleB.Id]);
		Assert.Equal(["Left", "Right"], new[] { candidate.TitleA.Name, candidate.TitleB.Name }.Order());
		Assert.Equal(MatchTier.Probable, candidate.Tier);
		Assert.Equal(new MatchEvidenceDto("Name", "Name exact", 40), Assert.Single(candidate.Evidence));
	}

	[Fact]
	public async Task Lists_another_state_when_asked()
	{
		var pending = await AddCandidateAsync(MatchCandidateState.Pending);
		var resolved = await AddCandidateAsync(MatchCandidateState.Resolved);

		var listed = await core.Client.GetFromJsonAsync<List<DuplicateCandidateDto>>("/duplicates?state=Resolved", CoreFixture.Json);

		Assert.Contains(listed!, c => c.Id == resolved.Id);
		Assert.DoesNotContain(listed!, c => c.Id == pending.Id);
	}

	[Fact]
	public async Task Sweep_queues_detection_for_every_title_once()
	{
		await AddCandidateAsync(MatchCandidateState.Pending);

		var first = await SweepAsync();

		await using var db = core.NewContext();
		var titles = await db.Titles.Select(t => t.Id).ToListAsync();
		var waiting = await db.BackgroundJobs
			.Where(j => j.Kind == BackgroundJobKind.DetectDuplicates && j.State == BackgroundJobState.Pending)
			.Select(j => j.TargetId!.Value)
			.ToListAsync();
		Assert.Equal(titles.Count, first.Titles);
		Assert.Subset(waiting.ToHashSet(), titles.ToHashSet());

		// Jobs never run here, so every title still has one waiting.
		Assert.Equal(new SweepResultDto(titles.Count, 0), await SweepAsync());
	}

	private async Task<SweepResultDto> SweepAsync()
	{
		var response = await core.Client.PostAsync("/duplicates/sweep", null);
		response.EnsureSuccessStatusCode();
		return (await response.Content.ReadFromJsonAsync<SweepResultDto>(CoreFixture.Json))!;
	}

	private async Task<TitleMatchCandidate> AddCandidateAsync(MatchCandidateState state)
	{
		var left = new Title { Id = Guid.NewGuid(), Name = "Left" };
		var right = new Title { Id = Guid.NewGuid(), Name = "Right" };
		var (a, b) = PairOrder.Of(left.Id, right.Id);
		var candidate = new TitleMatchCandidate
		{
			Id = Guid.NewGuid(), TitleAId = a, TitleBId = b, Score = 40, Tier = MatchTier.Probable,
			State = state, DetectedAt = DateTime.UtcNow,
			Evidence = [new MatchEvidence { Code = "Name", Detail = "Name exact", Weight = 40 }]
		};

		await using var db = core.NewContext();
		db.AddRange(left, right, candidate);
		await db.SaveChangesAsync();
		return candidate;
	}
}
