using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Features.MergeFeature;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class MergeTests(CoreFixture core)
{
	[Fact]
	public async Task Moves_the_losers_sources_and_keeps_the_winners_primary()
	{
		var winner = await AddTitleAsync("Winner", sources: 1);
		var loser = await AddTitleAsync("Loser", sources: 2);

		var response = await MergeAsync(loser.Id, winner.Id);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.Equal(winner.Id, (await response.Content.ReadFromJsonAsync<TitleDto>(CoreFixture.Json))!.Id);

		await using var db = core.NewContext();
		var sources = await db.TitleSources.Where(s => s.TitleId == winner.Id).ToListAsync();
		Assert.Equal(3, sources.Count);
		Assert.Equal(winner.Sources[0].Id, Assert.Single(sources, s => s.IsPrimary).Id);
		Assert.False(await db.Titles.AnyAsync(t => t.Id == loser.Id));
	}

	[Fact]
	public async Task Keeps_the_losers_names_tags_and_links_on_the_winner()
	{
		var winner = await AddTitleAsync("Кіт і Дракон", alternativeNames: ["Neko to Ryuu"], tags: ["#neko"], links: ["https://a"]);
		var loser = await AddTitleAsync("Котодракон", alternativeNames: ["NEKO TO RYUU", "The Cat and the Dragon"], tags: ["#NEKO", "#cat"], links: ["https://a", "https://b"]);

		await MergeAsync(loser.Id, winner.Id);

		await using var db = core.NewContext();
		var merged = await db.Titles.SingleAsync(t => t.Id == winner.Id);
		Assert.Equal(["Neko to Ryuu", "The Cat and the Dragon", "Котодракон"], merged.AlternativeNames);
		Assert.Equal(["#neko", "#cat"], merged.Tags);
		Assert.Equal(["https://a", "https://b"], merged.ExternalLinks);
		Assert.Equal("Кіт і Дракон", merged.Name);
	}

	[Theory]
	[InlineData(TitleStatus.NotDecided, TitleStatus.Watching, TitleStatus.Watching)]
	[InlineData(TitleStatus.ToWatch, TitleStatus.Watching, TitleStatus.ToWatch)]
	[InlineData(TitleStatus.NotDecided, TitleStatus.NotDecided, TitleStatus.NotDecided)]
	public async Task Keeps_the_winners_status_unless_it_is_undecided(
		TitleStatus winnerStatus, TitleStatus loserStatus, TitleStatus expected)
	{
		var winner = await AddTitleAsync("Winner", status: winnerStatus);
		var loser = await AddTitleAsync("Loser", status: loserStatus);

		await MergeAsync(loser.Id, winner.Id);

		await using var db = core.NewContext();
		Assert.Equal(expected, (await db.Titles.SingleAsync(t => t.Id == winner.Id)).Status);
	}

	[Fact]
	public async Task Records_what_the_loser_was()
	{
		var winner = await AddTitleAsync("Winner");
		var loser = await AddTitleAsync("Loser", status: TitleStatus.Dropped, tags: ["#mine"], sources: 2);

		await MergeAsync(loser.Id, winner.Id);

		await using var db = core.NewContext();
		var record = await db.TitleMergeRecords.SingleAsync(r => r.LoserTitleId == loser.Id);
		Assert.Equal(winner.Id, record.WinnerTitleId);
		Assert.Equal("test", record.MergedBy);
		Assert.Null(record.ScoreAtMerge);

		var snapshot = JsonDocument.Parse(record.LoserSnapshot).RootElement;
		Assert.Equal("Loser", snapshot.GetProperty("Name").GetString());
		Assert.Equal("Dropped", snapshot.GetProperty("Status").GetString());
		Assert.Equal(loser.Sources[0].Id, snapshot.GetProperty("PrimarySourceId").GetGuid());
		Assert.Equal(2, snapshot.GetProperty("SourceIds").GetArrayLength());
	}

	[Fact]
	public async Task Records_what_the_winner_was_before_taking_anything()
	{
		var winner = await AddTitleAsync("Winner", tags: ["#own"]);
		var loser = await AddTitleAsync("Loser", status: TitleStatus.Dropped, tags: ["#mine"]);

		await MergeAsync(loser.Id, winner.Id);

		await using var db = core.NewContext();
		var record = await db.TitleMergeRecords.SingleAsync(r => r.LoserTitleId == loser.Id);
		var snapshot = JsonDocument.Parse(record.WinnerSnapshot!).RootElement;
		Assert.Equal("NotDecided", snapshot.GetProperty("Status").GetString());
		Assert.Equal(["#own"], snapshot.GetProperty("Tags").EnumerateArray().Select(t => t.GetString()));
		Assert.Empty(snapshot.GetProperty("AlternativeNames").EnumerateArray());
		Assert.Equal(winner.Sources[0].Id, snapshot.GetProperty("PrimarySourceId").GetGuid());
	}

	[Fact]
	public async Task A_record_outlives_its_winner_merged_on()
	{
		var first = await AddTitleAsync("First");
		var second = await AddTitleAsync("Second");
		var third = await AddTitleAsync("Third");

		await MergeAsync(first.Id, second.Id);
		await MergeAsync(second.Id, third.Id);

		await using var db = core.NewContext();
		Assert.True(await db.TitleMergeRecords.AnyAsync(r => r.LoserTitleId == first.Id && r.WinnerTitleId == second.Id));
	}

	[Fact]
	public async Task Takes_the_losers_approved_id_when_the_winners_is_not_approved()
	{
		var winner = await AddTitleAsync("Winner", ids: (1001, ResolutionState.Provisional), airingYear: 2020, externalNames: ["Wrong Entry"]);
		var loser = await AddTitleAsync("Loser", ids: (1002, ResolutionState.Approved), airingYear: 2026, externalNames: ["Right Entry"]);

		await MergeAsync(loser.Id, winner.Id);

		await using var db = core.NewContext();
		var merged = await db.Titles.SingleAsync(t => t.Id == winner.Id);
		Assert.Equal(1002, merged.ExternalIds.AniListId);
		Assert.Equal(ResolutionState.Approved, merged.ExternalIds.State);
		Assert.Equal("checker", merged.ExternalIds.ApprovedBy);
		Assert.Equal(2026, merged.AiringYear);
		Assert.Equal(["Right Entry"], merged.ExternalNames);
	}

	[Theory]
	[InlineData(ResolutionState.Approved, ResolutionState.Approved)]
	[InlineData(ResolutionState.Approved, ResolutionState.Provisional)]
	[InlineData(ResolutionState.NoMatch, ResolutionState.Provisional)]
	public async Task Keeps_the_winners_id_otherwise(ResolutionState winnerState, ResolutionState loserState)
	{
		var winnerId = Random.Shared.Next(10_000, int.MaxValue);
		var winner = await AddTitleAsync("Winner", ids: (winnerState == ResolutionState.NoMatch ? null : winnerId, winnerState));
		var loser = await AddTitleAsync("Loser", ids: (winnerId + 1, loserState));

		await MergeAsync(loser.Id, winner.Id);

		await using var db = core.NewContext();
		var merged = await db.Titles.SingleAsync(t => t.Id == winner.Id);
		Assert.Equal(winnerState, merged.ExternalIds.State);
		Assert.Equal(winnerState == ResolutionState.NoMatch ? null : winnerId, merged.ExternalIds.AniListId);
	}

	[Fact]
	public async Task Gives_the_winner_the_losers_not_duplicate_verdicts()
	{
		var winner = await AddTitleAsync("Winner");
		var loser = await AddTitleAsync("Loser");
		var other = await AddTitleAsync("Other");
		var alreadyDecided = await AddTitleAsync("Decided");
		await AddVerdictAsync(loser.Id, other.Id, score: 33);
		await AddVerdictAsync(loser.Id, alreadyDecided.Id, score: 10);
		await AddVerdictAsync(winner.Id, alreadyDecided.Id, score: 12);
		await AddVerdictAsync(loser.Id, winner.Id, score: 5);

		await MergeAsync(loser.Id, winner.Id);

		await using var db = core.NewContext();
		var copied = await VerdictAsync(db, winner.Id, other.Id);
		Assert.Equal((MatchVerdict.NotDuplicate, 33), (copied!.Verdict, copied.ScoreAtDecision));
		Assert.Equal(12, (await VerdictAsync(db, winner.Id, alreadyDecided.Id))!.ScoreAtDecision);
		Assert.NotNull(await VerdictAsync(db, loser.Id, other.Id));
	}

	[Fact]
	public async Task Queues_detection_for_the_winner()
	{
		var winner = await AddTitleAsync("Winner");
		var loser = await AddTitleAsync("Loser");

		await MergeAsync(loser.Id, winner.Id);

		await using var db = core.NewContext();
		Assert.True(await db.BackgroundJobs.AnyAsync(j =>
			j.Kind == BackgroundJobKind.DetectDuplicates
			&& j.TargetId == winner.Id
			&& j.State == BackgroundJobState.Pending));
	}

	[Fact]
	public async Task Refuses_to_merge_a_title_into_itself()
	{
		var title = await AddTitleAsync("Alone");

		var response = await MergeAsync(title.Id, title.Id);

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		await using var db = core.NewContext();
		Assert.True(await db.Titles.AnyAsync(t => t.Id == title.Id));
	}

	[Fact]
	public async Task Answers_not_found_and_changes_nothing_when_either_title_is_missing()
	{
		var title = await AddTitleAsync("Present");

		Assert.Equal(HttpStatusCode.NotFound, (await MergeAsync(title.Id, Guid.NewGuid())).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await MergeAsync(Guid.NewGuid(), title.Id)).StatusCode);

		await using var db = core.NewContext();
		Assert.Single(await db.TitleSources.Where(s => s.TitleId == title.Id).ToListAsync());
	}

	[Fact]
	public async Task Leaves_both_titles_untouched_when_it_fails_part_way()
	{
		var winner = await AddTitleAsync("Winner", alternativeNames: ["Kept"]);
		var loser = await AddTitleAsync("Loser", sources: 2);

		// Fails the last write before commit, after sources have moved and the loser was deleted.
		var options = new DbContextOptionsBuilder<CoreContext>()
			.UseNpgsql(core.ConnectionString)
			.AddInterceptors(new FailOnMergeRecord())
			.Options;
		await using (var failing = new CoreContext(options))
		{
			var merger = new TitleMerger(failing, new NoQueue());
			var failure = await Assert.ThrowsAsync<DbUpdateException>(() =>
				merger.MergeAsync(loser.Id, winner.Id, "test", null, CancellationToken.None));
			Assert.Equal("injected failure", failure.InnerException?.Message);
		}

		await using var db = core.NewContext();
		Assert.True(await db.Titles.AnyAsync(t => t.Id == loser.Id));
		var loserSources = await db.TitleSources.Where(s => s.TitleId == loser.Id).ToListAsync();
		Assert.Equal(2, loserSources.Count);
		Assert.Equal(loser.Sources[0].Id, Assert.Single(loserSources, s => s.IsPrimary).Id);
		Assert.Equal(["Kept"], (await db.Titles.SingleAsync(t => t.Id == winner.Id)).AlternativeNames);
		Assert.False(await db.TitleMergeRecords.AnyAsync(r => r.LoserTitleId == loser.Id));
	}

	private async Task AddVerdictAsync(Guid x, Guid y, int score)
	{
		var (a, b) = PairOrder.Of(x, y);
		await using var db = core.NewContext();
		db.TitleMatchVerdicts.Add(new TitleMatchVerdict
		{
			Id = Guid.NewGuid(),
			TitleAId = a,
			TitleBId = b,
			Verdict = MatchVerdict.NotDuplicate,
			ScoreAtDecision = score,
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

	private Task<HttpResponseMessage> MergeAsync(Guid loserId, Guid winnerId) =>
		core.Client.PostAsJsonAsync($"/titles/{loserId}/merge-into/{winnerId}", new MergeTitlesDto("test"));

	private async Task<Title> AddTitleAsync(
		string name,
		TitleStatus status = TitleStatus.NotDecided,
		List<string>? alternativeNames = null,
		List<string>? tags = null,
		List<string>? links = null,
		int sources = 1,
		(int? AniListId, ResolutionState State)? ids = null,
		int? airingYear = null,
		List<string>? externalNames = null)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = name,
			Status = status,
			AlternativeNames = alternativeNames ?? [],
			ExternalNames = externalNames ?? [],
			Tags = tags ?? [],
			ExternalLinks = links ?? [],
			AiringYear = airingYear,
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
				Link = $"https://t.me/team{i}/1",
				ReleaserName = $"team {i}",
				ChannelId = $"team{i}",
				RegisteredDate = DateTime.UtcNow,
				OriginalDate = DateTime.UtcNow
			})]
		};

		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title;
	}

	private sealed class FailOnMergeRecord : DbCommandInterceptor
	{
		public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
			DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default) =>
			command.CommandText.Contains("INSERT INTO \"TitleMergeRecords\"", StringComparison.Ordinal)
				? throw new InvalidOperationException("injected failure")
				: base.ReaderExecutingAsync(command, eventData, result, ct);

		public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
			DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default) =>
			command.CommandText.Contains("INSERT INTO \"TitleMergeRecords\"", StringComparison.Ordinal)
				? throw new InvalidOperationException("injected failure")
				: base.NonQueryExecutingAsync(command, eventData, result, ct);
	}

	private sealed class NoQueue : IBackgroundJobQueue
	{
		public Task<BackgroundJob?> EnqueueAsync(BackgroundJobKind kind, Guid? targetId, CancellationToken ct = default) =>
			Task.FromResult<BackgroundJob?>(null);
	}
}
