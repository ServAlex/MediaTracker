using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class UndoMergeTests(CoreFixture core)
{
	[Fact]
	public async Task The_loser_comes_back_under_its_id_and_the_winner_gives_back_what_it_took()
	{
		var winner = await AddTitleAsync("Winner", tags: ["#own"]);
		var loser = await AddTitleAsync("Loser", TitleStatus.Dropped, alternativeNames: ["Other name"], tags: ["#mine"], sources: 2);
		await MergeAsync(loser.Id, winner.Id);

		var merge = Assert.Single(await MergesAsync(winner.Id));
		Assert.Equal((loser.Id, "Loser", 2), (merge.LoserTitleId, merge.LoserName, merge.SourceCount));

		var response = await UndoAsync(merge.Id);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var restored = (await response.Content.ReadFromJsonAsync<TitleDto>(CoreFixture.Json))!;
		Assert.Equal((loser.Id, "Loser", TitleStatus.Dropped, 2), (restored.Id, restored.Name, restored.Status, restored.SourceCount));
		Assert.Equal(["Other name"], restored.AlternativeNames);
		Assert.Equal(["#mine"], restored.Tags);

		await using var db = core.NewContext();
		var back = await db.Titles.Include(t => t.Sources).SingleAsync(t => t.Id == loser.Id);
		Assert.Equal(loser.Sources[0].Id, Assert.Single(back.Sources, s => s.IsPrimary).Id);
		var kept = await db.Titles.Include(t => t.Sources).SingleAsync(t => t.Id == winner.Id);
		Assert.Equal([winner.Sources[0].Id], kept.Sources.Select(s => s.Id));
		Assert.True(kept.Sources[0].IsPrimary);
		Assert.Equal((TitleStatus.NotDecided, 0), (kept.Status, kept.AlternativeNames.Count));
		Assert.Equal(["#own"], kept.Tags);
		Assert.Equal(MatchVerdict.NotDuplicate, (await VerdictAsync(db, winner.Id, loser.Id))?.Verdict);
		Assert.Empty(await MergesAsync(winner.Id));
	}

	[Fact]
	public async Task The_id_that_merged_them_is_looked_up_afresh()
	{
		var winner = await AddTitleAsync("Owner", ids: (4101, ResolutionState.Approved));
		var loser = await AddTitleAsync("Wrongly set", ids: (4101, ResolutionState.Provisional));
		await MergeAsync(loser.Id, winner.Id);

		await UndoAsync(Assert.Single(await MergesAsync(winner.Id)).Id);

		await using var db = core.NewContext();
		var restored = await db.Titles.SingleAsync(t => t.Id == loser.Id);
		Assert.Equal((null, ResolutionState.Unresolved), (restored.ExternalIds.AniListId, restored.ExternalIds.State));
		var owner = await db.Titles.SingleAsync(t => t.Id == winner.Id);
		Assert.Equal((4101, ResolutionState.Approved), (owner.ExternalIds.AniListId, owner.ExternalIds.State));
	}

	[Fact]
	public async Task An_approved_id_the_winner_took_goes_back_and_the_winner_gets_its_own()
	{
		var winner = await AddTitleAsync("Winner", ids: (4111, ResolutionState.Provisional), airingYear: 2020);
		var loser = await AddTitleAsync("Loser", ids: (4112, ResolutionState.Approved), airingYear: 2026);
		await MergeAsync(loser.Id, winner.Id);

		await UndoAsync(Assert.Single(await MergesAsync(winner.Id)).Id);

		await using var db = core.NewContext();
		var restored = await db.Titles.SingleAsync(t => t.Id == loser.Id);
		Assert.Equal((4112, ResolutionState.Approved, 2026), (restored.ExternalIds.AniListId, restored.ExternalIds.State, restored.AiringYear));
		var kept = await db.Titles.SingleAsync(t => t.Id == winner.Id);
		Assert.Equal((4111, ResolutionState.Provisional, 2020), (kept.ExternalIds.AniListId, kept.ExternalIds.State, kept.AiringYear));
	}

	[Fact]
	public async Task Without_the_winners_snapshot_what_the_merge_gave_is_guessed_from_the_sources_it_keeps()
	{
		var winner = await AddTitleAsync("Winner");
		var loser = await AddTitleAsync("Loser", TitleStatus.Dropped, tags: ["#mine"]);
		await MergeAsync(loser.Id, winner.Id);
		await using (var older = core.NewContext())
			await older.TitleMergeRecords
				.Where(r => r.LoserTitleId == loser.Id)
				.ExecuteUpdateAsync(set => set.SetProperty(r => r.WinnerSnapshot, (string?)null));

		await UndoAsync(Assert.Single(await MergesAsync(winner.Id)).Id);

		await using var db = core.NewContext();
		var kept = await db.Titles.SingleAsync(t => t.Id == winner.Id);
		Assert.Empty(kept.AlternativeNames);
		Assert.Empty(kept.Tags);
		// What it was before cannot be told.
		Assert.Equal(TitleStatus.Dropped, kept.Status);
	}

	[Fact]
	public async Task The_copies_of_the_losers_verdicts_go_and_its_own_stay()
	{
		var winner = await AddTitleAsync("Winner");
		var loser = await AddTitleAsync("Loser");
		var other = await AddTitleAsync("Other");
		await AddVerdictAsync(loser.Id, other.Id);
		await MergeAsync(loser.Id, winner.Id);

		await UndoAsync(Assert.Single(await MergesAsync(winner.Id)).Id);

		await using var db = core.NewContext();
		Assert.Null(await VerdictAsync(db, winner.Id, other.Id));
		Assert.NotNull(await VerdictAsync(db, loser.Id, other.Id));
	}

	[Fact]
	public async Task A_merge_into_a_title_merged_on_is_offered_once_that_one_is_undone()
	{
		var first = await AddTitleAsync("First");
		var second = await AddTitleAsync("Second");
		var third = await AddTitleAsync("Third");
		await MergeAsync(first.Id, second.Id);
		await MergeAsync(second.Id, third.Id);

		var outer = Assert.Single(await MergesAsync(third.Id));
		Assert.Equal((second.Id, 2), (outer.LoserTitleId, outer.SourceCount));
		Assert.Equal(HttpStatusCode.OK, (await UndoAsync(outer.Id)).StatusCode);

		var inner = Assert.Single(await MergesAsync(second.Id));
		Assert.Equal(first.Id, inner.LoserTitleId);
		Assert.Equal(HttpStatusCode.OK, (await UndoAsync(inner.Id)).StatusCode);
		Assert.Equal(HttpStatusCode.Conflict, (await UndoAsync(inner.Id)).StatusCode);
	}

	private async Task<List<MergeRecordDto>> MergesAsync(Guid titleId) =>
		(await core.Client.GetFromJsonAsync<List<MergeRecordDto>>($"/titles/{titleId}/merges", CoreFixture.Json))!;

	private Task<HttpResponseMessage> UndoAsync(Guid recordId) =>
		core.Client.PostAsJsonAsync($"/merges/{recordId}/undo", new UndoMergeDto("test"));

	private async Task MergeAsync(Guid loserId, Guid winnerId) =>
		(await core.Client.PostAsJsonAsync($"/titles/{loserId}/merge-into/{winnerId}", new MergeTitlesDto("test")))
		.EnsureSuccessStatusCode();

	private async Task AddVerdictAsync(Guid x, Guid y)
	{
		var (a, b) = PairOrder.Of(x, y);
		await using var db = core.NewContext();
		db.TitleMatchVerdicts.Add(new TitleMatchVerdict
		{
			Id = Guid.NewGuid(),
			TitleAId = a,
			TitleBId = b,
			Verdict = MatchVerdict.NotDuplicate,
			DecidedAt = DateTime.UtcNow,
			DecidedBy = "test"
		});
		await db.SaveChangesAsync();
	}

	private static Task<TitleMatchVerdict?> VerdictAsync(CoreContext db, Guid x, Guid y)
	{
		var (a, b) = PairOrder.Of(x, y);
		return db.TitleMatchVerdicts.SingleOrDefaultAsync(v => v.TitleAId == a && v.TitleBId == b);
	}

	private async Task<Title> AddTitleAsync(
		string name,
		TitleStatus status = TitleStatus.NotDecided,
		List<string>? alternativeNames = null,
		List<string>? tags = null,
		int sources = 1,
		(int AniListId, ResolutionState State)? ids = null,
		int? airingYear = null)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = name,
			Status = status,
			AlternativeNames = alternativeNames ?? [],
			Tags = tags ?? [],
			AiringYear = airingYear,
			CreatedAt = DateTime.UtcNow,
			ExternalIds = new ExternalIds
			{
				AniListId = ids?.AniListId,
				State = ids?.State ?? ResolutionState.Unresolved,
				ApprovedBy = ids?.State == ResolutionState.Approved ? "checker" : null
			},
			Sources = [.. Enumerable.Range(0, sources).Select(i => new TitleSource
			{
				Id = Guid.NewGuid(),
				IsPrimary = i == 0,
				Names = [name],
				Link = $"https://t.me/{name.Replace(' ', '_')}{i}/1",
				ReleaserName = $"team {i}",
				ChannelId = $"team{i}",
				RegisteredDate = DateTime.UtcNow.AddMinutes(i),
				OriginalDate = DateTime.UtcNow
			})]
		};

		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title;
	}
}
