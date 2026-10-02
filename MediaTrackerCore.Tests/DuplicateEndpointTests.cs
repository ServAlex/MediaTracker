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

	[Fact]
	public async Task Lists_only_pairs_involving_a_title()
	{
		var wanted = await AddCandidateAsync(MatchCandidateState.Pending);
		var other = await AddCandidateAsync(MatchCandidateState.Pending);

		var listed = await ListAsync($"/duplicates?titleId={wanted.TitleBId}");

		Assert.Contains(listed, c => c.Id == wanted.Id);
		Assert.DoesNotContain(listed, c => c.Id == other.Id);
	}

	[Fact]
	public async Task Lists_only_pairs_where_a_title_matches_the_search()
	{
		var word = $"needle{Guid.NewGuid():N}";
		var wanted = await AddCandidateAsync(MatchCandidateState.Pending, rightName: $"Some {word} show");
		var other = await AddCandidateAsync(MatchCandidateState.Pending);

		var listed = await ListAsync($"/duplicates?query={word.ToUpperInvariant()}");

		Assert.Equal([wanted.Id], listed.Select(c => c.Id));
		Assert.DoesNotContain(listed, c => c.Id == other.Id);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task Merges_into_the_title_the_reviewer_chose(bool keepA)
	{
		var candidate = await AddCandidateAsync(MatchCandidateState.Pending);
		var (winner, loser) = keepA ? (candidate.TitleAId, candidate.TitleBId) : (candidate.TitleBId, candidate.TitleAId);

		var response = await core.Client.PostAsJsonAsync($"/duplicates/{candidate.Id}/merge", new MergeCandidateDto(winner, "reviewer"));

		Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
		await using var db = core.NewContext();
		Assert.True(await db.Titles.AnyAsync(t => t.Id == winner));
		Assert.False(await db.Titles.AnyAsync(t => t.Id == loser));
		Assert.False(await db.TitleMatchCandidates.AnyAsync(c => c.Id == candidate.Id));
		var record = await db.TitleMergeRecords.SingleAsync(r => r.LoserTitleId == loser);
		Assert.Equal((winner, "reviewer", (int?)40), (record.WinnerTitleId, record.MergedBy, record.ScoreAtMerge));
	}

	[Fact]
	public async Task Refuses_a_winner_from_outside_the_pair_and_a_pair_that_is_gone()
	{
		var candidate = await AddCandidateAsync(MatchCandidateState.Pending);

		var outsider = await core.Client.PostAsJsonAsync($"/duplicates/{candidate.Id}/merge", new MergeCandidateDto(Guid.NewGuid(), "reviewer"));
		var gone = await core.Client.PostAsJsonAsync($"/duplicates/{Guid.NewGuid()}/merge", new MergeCandidateDto(candidate.TitleAId, "reviewer"));

		Assert.Equal(HttpStatusCode.BadRequest, outsider.StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
	}

	[Fact]
	public async Task Records_not_a_duplicate_with_the_score_and_closes_the_pair()
	{
		var candidate = await AddCandidateAsync(MatchCandidateState.Pending);

		var first = await core.Client.PostAsJsonAsync($"/duplicates/{candidate.Id}/not-duplicate", new NotDuplicateDto("reviewer"));
		var again = await core.Client.PostAsJsonAsync($"/duplicates/{candidate.Id}/not-duplicate", new NotDuplicateDto("reviewer"));
		var unknown = await core.Client.PostAsJsonAsync($"/duplicates/{Guid.NewGuid()}/not-duplicate", new NotDuplicateDto("reviewer"));

		Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.NotFound],
			new[] { first.StatusCode, again.StatusCode, unknown.StatusCode });
		await using var db = core.NewContext();
		var verdict = await db.TitleMatchVerdicts.SingleAsync(v => v.TitleAId == candidate.TitleAId && v.TitleBId == candidate.TitleBId);
		Assert.Equal((MatchVerdict.NotDuplicate, 40, "reviewer"), (verdict.Verdict, verdict.ScoreAtDecision, verdict.DecidedBy));
		Assert.Equal(MatchCandidateState.Resolved, (await db.TitleMatchCandidates.SingleAsync(c => c.Id == candidate.Id)).State);
	}

	private async Task<List<DuplicateCandidateDto>> ListAsync(string url) =>
		(await core.Client.GetFromJsonAsync<List<DuplicateCandidateDto>>(url, CoreFixture.Json))!;

	private async Task<TitleMatchCandidate> AddCandidateAsync(MatchCandidateState state, string rightName = "Right")
	{
		var left = new Title { Id = Guid.NewGuid(), Name = "Left" };
		var right = new Title { Id = Guid.NewGuid(), Name = rightName };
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
