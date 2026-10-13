using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.ExternalIdFeature;
using MediaTrackerCore.Features.MergeFeature;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Npgsql;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class ApprovalTests(CoreFixture core)
{
	[Fact]
	public async Task Approves_a_provisional_id_and_says_nothing_was_merged()
	{
		var title = await AddTitleAsync(ResolutionState.Provisional);

		var response = await ApproveAsync(title.Id);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.Equal(new ApproveExternalIdsResultDto(title.Id, null),
			await response.Content.ReadFromJsonAsync<ApproveExternalIdsResultDto>(CoreFixture.Json));

		await using var db = core.NewContext();
		var approved = await db.Titles.SingleAsync(t => t.Id == title.Id);
		Assert.Equal(ResolutionState.Approved, approved.ExternalIds.State);
		Assert.Equal("test", approved.ExternalIds.ApprovedBy);
	}

	[Fact]
	public async Task Answers_the_same_when_approved_again()
	{
		var title = await AddTitleAsync(ResolutionState.Approved);

		var response = await ApproveAsync(title.Id);

		Assert.Equal(new ApproveExternalIdsResultDto(title.Id, null),
			await response.Content.ReadFromJsonAsync<ApproveExternalIdsResultDto>(CoreFixture.Json));
	}

	[Fact]
	public async Task Conflicts_when_there_is_nothing_to_approve()
	{
		var title = await AddTitleAsync(ResolutionState.NoMatch);

		Assert.Equal(HttpStatusCode.Conflict, (await ApproveAsync(title.Id)).StatusCode);
	}

	[Fact]
	public async Task Merges_into_the_title_that_already_has_the_id_approved()
	{
		var aniListId = NewAniListId();
		var holder = await AddTitleAsync(ResolutionState.Approved, aniListId);
		var title = await AddTitleAsync(ResolutionState.Provisional, aniListId);

		var response = await ApproveAsync(title.Id);

		Assert.Equal(new ApproveExternalIdsResultDto(title.Id, holder.Id),
			await response.Content.ReadFromJsonAsync<ApproveExternalIdsResultDto>(CoreFixture.Json));

		await using var db = core.NewContext();
		Assert.False(await db.Titles.AnyAsync(t => t.Id == title.Id));
		Assert.Equal(2, await db.TitleSources.CountAsync(s => s.TitleId == holder.Id));
		Assert.Equal("test", (await db.TitleMergeRecords.SingleAsync(r => r.LoserTitleId == title.Id)).MergedBy);
	}

	[Fact]
	public async Task Lets_many_titles_hold_an_id_provisionally_but_one_approved()
	{
		var aniListId = NewAniListId();
		await AddTitleAsync(ResolutionState.Provisional, aniListId);
		await AddTitleAsync(ResolutionState.Provisional, aniListId);
		await AddTitleAsync(ResolutionState.Approved, aniListId);

		await Assert.ThrowsAsync<DbUpdateException>(() => AddTitleAsync(ResolutionState.Approved, aniListId));
	}

	[Fact]
	public async Task Merges_when_another_approval_of_the_same_id_lands_first()
	{
		var aniListId = NewAniListId();
		var rival = await AddTitleAsync(ResolutionState.Provisional, aniListId);
		var title = await AddTitleAsync(ResolutionState.Provisional, aniListId);

		// The rival is approved after this approval looked for a holder and before it writes.
		var options = new DbContextOptionsBuilder<CoreContext>()
			.UseNpgsql(core.ConnectionString)
			.AddInterceptors(new ApproveFirst(core.ConnectionString, rival.Id))
			.Options;

		ApprovalResult result;
		await using (var db = new CoreContext(options))
		{
			var queue = new NoQueue();
			var approval = new ExternalIdApproval(db, queue, Options.Create(new ExternalIdOptions()), new TitleMerger(db, queue));
			result = await approval.ApproveAsync(title.Id, "test", CancellationToken.None);
		}

		Assert.Equal(new ApprovalResult(ApprovalOutcome.Approved, MergedInto: rival.Id), result);
		await using var check = core.NewContext();
		Assert.False(await check.Titles.AnyAsync(t => t.Id == title.Id));
		Assert.Equal(ResolutionState.Approved, (await check.Titles.SingleAsync(t => t.Id == rival.Id)).ExternalIds.State);
	}

	private static int NewAniListId() => Random.Shared.Next(100_000, int.MaxValue);

	private Task<HttpResponseMessage> ApproveAsync(Guid id) =>
		core.Client.PostAsJsonAsync($"/titles/{id}/approve-external-id-resolution", new ApproveExternalIdsDto("test"));

	private async Task<Title> AddTitleAsync(ResolutionState state, int? aniListId = null)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = "Approval",
			ExternalIds = new ExternalIds
			{
				AniListId = state == ResolutionState.NoMatch ? null : aniListId ?? NewAniListId(),
				State = state
			},
			Sources =
			[
				new TitleSource
				{
					Id = Guid.NewGuid(), IsPrimary = true, Names = ["Approval"], RegisteredDate = DateTime.UtcNow,
					Link = "https://t.me/team/1", ReleaserName = "team", ChannelId = "team", OriginalDate = DateTime.UtcNow
				}
			]
		};

		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title;
	}

	/// <summary>Approves the rival over its own connection the first time this context updates a title.</summary>
	private sealed class ApproveFirst(string connectionString, Guid rivalId) : DbCommandInterceptor
	{
		private bool _done;

		public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
			DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
		{
			await ApproveRivalOnceAsync(command, ct);
			return await base.ReaderExecutingAsync(command, eventData, result, ct);
		}

		public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
			DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
		{
			await ApproveRivalOnceAsync(command, ct);
			return await base.NonQueryExecutingAsync(command, eventData, result, ct);
		}

		private async Task ApproveRivalOnceAsync(DbCommand command, CancellationToken ct)
		{
			if (_done || !command.CommandText.Contains("UPDATE \"Titles\"", StringComparison.Ordinal)) return;
			_done = true;

			await using var connection = new NpgsqlConnection(connectionString);
			await connection.OpenAsync(ct);
			await using var approve = new NpgsqlCommand(
				"""UPDATE "Titles" SET "ExternalIds_State" = 'Approved' WHERE "Id" = @id""", connection);
			approve.Parameters.AddWithValue("id", rivalId);
			await approve.ExecuteNonQueryAsync(ct);
		}
	}

	private sealed class NoQueue : IBackgroundJobQueue
	{
		public Task<BackgroundJob?> EnqueueAsync(BackgroundJobKind kind, Guid? targetId, CancellationToken ct = default) =>
			Task.FromResult<BackgroundJob?>(null);
	}
}
