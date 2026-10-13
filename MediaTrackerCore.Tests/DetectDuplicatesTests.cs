using System.Text.Json;
using MediaTrackerContracts.Duplicates;
using MediaTrackerContracts.Notifications;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace MediaTrackerCore.Tests;

/// <remarks>
/// The database is shared and the handler scores against every title in it, so each test names
/// its own show and asserts only on rows for its own titles.
/// </remarks>
[Collection(nameof(CoreCollection))]
public sealed class DetectDuplicatesTests(CoreFixture core)
{
	[Fact]
	public async Task Proposes_a_likely_pair_ordered_as_the_database_orders_it()
	{
		var show = NewShow();
		var aniListId = Random.Shared.Next(100_000, int.MaxValue);
		var left = await AddTitleAsync(show, aniListId);
		var right = await AddTitleAsync(show, aniListId);

		await DetectAsync(left.Id);

		var candidate = Assert.Single(await CandidatesAsync(left.Id, right.Id));
		Assert.Equal(PairOrder.Of(left.Id, right.Id), (candidate.TitleAId, candidate.TitleBId));
		Assert.Equal(MatchCandidateState.Pending, candidate.State);
		Assert.Equal(MatchTier.Strong, candidate.Tier);
		Assert.Equal(["IdMatch", "Name"], candidate.Evidence.Select(e => e.Code));
	}

	[Fact]
	public async Task Rewrites_the_same_row_when_run_again()
	{
		var show = NewShow();
		var left = await AddTitleAsync(show);
		var right = await AddTitleAsync(show);

		await DetectAsync(left.Id);
		await DetectAsync(right.Id);
		await DetectAsync(left.Id);

		Assert.Single(await CandidatesAsync(left.Id, right.Id));
	}

	[Fact]
	public async Task Never_proposes_a_pair_that_has_a_verdict()
	{
		var show = NewShow();
		var left = await AddTitleAsync(show);
		var right = await AddTitleAsync(show);
		var pair = PairOrder.Of(left.Id, right.Id);
		await AddAsync(new TitleMatchVerdict
		{
			Id = Guid.NewGuid(),
			TitleAId = pair.A,
			TitleBId = pair.B,
			Verdict = MatchVerdict.NotDuplicate,
			DecidedAt = DateTime.UtcNow
		});

		await DetectAsync(left.Id);

		Assert.Empty(await CandidatesAsync(left.Id, right.Id));
	}

	[Fact]
	public async Task Drops_a_pending_candidate_once_the_pair_has_a_verdict()
	{
		var show = NewShow();
		var left = await AddTitleAsync(show);
		var right = await AddTitleAsync(show);
		await DetectAsync(left.Id);
		var pair = PairOrder.Of(left.Id, right.Id);
		await AddAsync(new TitleMatchVerdict
		{
			Id = Guid.NewGuid(),
			TitleAId = pair.A,
			TitleBId = pair.B,
			Verdict = MatchVerdict.NotDuplicate,
			DecidedAt = DateTime.UtcNow
		});

		await DetectAsync(left.Id);

		Assert.Empty(await CandidatesAsync(left.Id, right.Id));
	}

	[Fact]
	public async Task Drops_a_pending_candidate_that_no_longer_scores()
	{
		var left = await AddTitleAsync(NewShow());
		var right = await AddTitleAsync(NewShow());
		await AddAsync(Candidate(left.Id, right.Id, MatchCandidateState.Pending));

		await DetectAsync(left.Id);

		Assert.Empty(await CandidatesAsync(left.Id, right.Id));
	}

	[Fact]
	public async Task Leaves_a_reviewed_candidate_as_it_was_while_its_verdict_stands()
	{
		var left = await AddTitleAsync(NewShow());
		var right = await AddTitleAsync(NewShow());
		await AddAsync(Candidate(left.Id, right.Id, MatchCandidateState.Resolved));
		await AddVerdictAsync(left.Id, right.Id);

		await DetectAsync(left.Id);

		var candidate = Assert.Single(await CandidatesAsync(left.Id, right.Id));
		Assert.Equal((MatchCandidateState.Resolved, 90), (candidate.State, candidate.Score));
	}

	[Fact]
	public async Task Proposes_again_a_pair_whose_verdict_was_invalidated()
	{
		var show = NewShow();
		var left = await AddTitleAsync(show);
		var right = await AddTitleAsync(show);
		// "Not a duplicate" resolved it, then the verdict was deleted.
		await AddAsync(Candidate(left.Id, right.Id, MatchCandidateState.Resolved, MatchTier.Probable, 40));

		await DetectAsync(right.Id);

		var candidate = Assert.Single(await CandidatesAsync(left.Id, right.Id));
		Assert.Equal((MatchCandidateState.Pending, MatchTier.Probable), (candidate.State, candidate.Tier));
	}

	[Fact]
	public async Task Notifies_when_a_reopened_pair_is_strong()
	{
		var show = NewShow();
		var aniListId = Random.Shared.Next(100_000, int.MaxValue);
		var left = await AddTitleAsync(show, aniListId);
		var right = await AddTitleAsync(show, aniListId);
		var reviewed = Candidate(left.Id, right.Id, MatchCandidateState.Resolved);
		await AddAsync(reviewed);

		await DetectAsync(left.Id);

		Assert.Single(await NotificationsForAsync(reviewed.Id));
	}

	[Fact]
	public async Task Notifies_when_a_new_pair_is_strong()
	{
		var show = NewShow();
		var aniListId = Random.Shared.Next(100_000, int.MaxValue);
		var left = await AddTitleAsync(show, aniListId);
		var right = await AddTitleAsync(show, aniListId);

		await DetectAsync(left.Id);

		var candidate = Assert.Single(await CandidatesAsync(left.Id, right.Id));
		var notification = Assert.Single(await NotificationsForAsync(candidate.Id));
		Assert.Contains(show, notification.Summary);
	}

	[Fact]
	public async Task Notifies_when_a_pair_is_lifted_to_strong()
	{
		var show = NewShow();
		var aniListId = Random.Shared.Next(100_000, int.MaxValue);
		var left = await AddTitleAsync(show, aniListId);
		var right = await AddTitleAsync(show, aniListId);
		var weak = Candidate(left.Id, right.Id, MatchCandidateState.Pending, MatchTier.Weak, 20);
		await AddAsync(weak);

		await DetectAsync(left.Id);

		Assert.Single(await NotificationsForAsync(weak.Id));
	}

	[Fact]
	public async Task Does_not_notify_again_while_a_pair_stays_strong()
	{
		var show = NewShow();
		var aniListId = Random.Shared.Next(100_000, int.MaxValue);
		var left = await AddTitleAsync(show, aniListId);
		var right = await AddTitleAsync(show, aniListId);

		await DetectAsync(left.Id);
		await DetectAsync(right.Id);

		var candidate = Assert.Single(await CandidatesAsync(left.Id, right.Id));
		Assert.Single(await NotificationsForAsync(candidate.Id));
	}

	[Fact]
	public async Task Does_not_notify_below_strong()
	{
		var show = NewShow();
		var left = await AddTitleAsync(show);
		var right = await AddTitleAsync(show);

		await DetectAsync(left.Id);

		var candidate = Assert.Single(await CandidatesAsync(left.Id, right.Id));
		Assert.Equal(MatchTier.Probable, candidate.Tier);
		Assert.Empty(await NotificationsForAsync(candidate.Id));
	}

	[Fact]
	public async Task Does_nothing_for_a_title_that_is_gone()
	{
		await DetectAsync(Guid.NewGuid());
	}

	[Fact]
	public async Task Orders_pairs_as_postgres_compares_uuids()
	{
		await using var connection = new NpgsqlConnection(core.ConnectionString);
		await connection.OpenAsync();

		for (var i = 0; i < 500; i++)
		{
			var (a, b) = PairOrder.Of(Guid.NewGuid(), Guid.NewGuid());

			await using var compare = new NpgsqlCommand("SELECT @a < @b", connection);
			compare.Parameters.AddWithValue("a", a);
			compare.Parameters.AddWithValue("b", b);
			Assert.True((bool)(await compare.ExecuteScalarAsync())!, $"{a} should sort before {b}");
		}
	}

	private static string NewShow() => $"Show {Guid.NewGuid():N}";

	private async Task DetectAsync(Guid titleId)
	{
		using var scope = core.Services.CreateScope();
		var handler = scope.ServiceProvider.GetRequiredKeyedService<IBackgroundJobHandler>(BackgroundJobKind.DetectDuplicates);
		await handler.HandleAsync(
			new BackgroundJob { Id = Guid.NewGuid(), Kind = BackgroundJobKind.DetectDuplicates, TargetId = titleId },
			CancellationToken.None);
	}

	private async Task<List<TitleMatchCandidate>> CandidatesAsync(Guid x, Guid y)
	{
		var (a, b) = PairOrder.Of(x, y);
		await using var db = core.NewContext();
		return await db.TitleMatchCandidates.Where(c => c.TitleAId == a && c.TitleBId == b).ToListAsync();
	}

	private Task AddVerdictAsync(Guid x, Guid y)
	{
		var pair = PairOrder.Of(x, y);
		return AddAsync(new TitleMatchVerdict
		{
			Id = Guid.NewGuid(),
			TitleAId = pair.A,
			TitleBId = pair.B,
			Verdict = MatchVerdict.NotDuplicate,
			DecidedAt = DateTime.UtcNow
		});
	}

	private async Task<List<Notification>> NotificationsForAsync(Guid candidateId)
	{
		await using var db = core.NewContext();
		var notifications = await db.Notifications.Where(n => n.Kind == NotificationKind.DuplicatesDetected).ToListAsync();
		// Other tests seed notifications of their own, without a candidate.
		return [.. notifications.Where(n =>
			JsonDocument.Parse(n.Payload!).RootElement.TryGetProperty("candidateId", out var id) && id.GetGuid() == candidateId)];
	}

	private static TitleMatchCandidate Candidate(
		Guid x, Guid y, MatchCandidateState state, MatchTier tier = MatchTier.Strong, int score = 90)
	{
		var (a, b) = PairOrder.Of(x, y);
		return new TitleMatchCandidate
		{
			Id = Guid.NewGuid(),
			TitleAId = a,
			TitleBId = b,
			Score = score,
			Tier = tier,
			State = state,
			DetectedAt = DateTime.UtcNow,
			Evidence = [new MatchEvidence { Code = "Name", Detail = "seeded", Weight = 90 }]
		};
	}

	private async Task<Title> AddTitleAsync(string show, int? aniListId = null)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = show,
			ExternalIds = new ExternalIds
			{
				AniListId = aniListId,
				State = aniListId is null ? ResolutionState.Unresolved : ResolutionState.Provisional
			},
			Sources =
			[
				new TitleSource
				{
					Id = Guid.NewGuid(), IsPrimary = true, Names = [show], RegisteredDate = DateTime.UtcNow,
					Link = "https://t.me/team/1", ReleaserName = "team", ChannelId = "team", OriginalDate = DateTime.UtcNow
				}
			]
		};

		await AddAsync(title);
		return title;
	}

	private async Task AddAsync(object entity)
	{
		await using var db = core.NewContext();
		db.Add(entity);
		await db.SaveChangesAsync();
	}
}
