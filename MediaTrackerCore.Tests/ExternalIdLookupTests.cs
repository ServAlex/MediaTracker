using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Tests.Infrastructure;

namespace MediaTrackerCore.Tests;

/// <summary>A title's details tell "searched, found nothing" from "not searched" and from "failed".</summary>
[Collection(nameof(CoreCollection))]
public sealed class ExternalIdLookupTests(CoreFixture core)
{
	[Fact]
	public async Task A_no_match_says_what_was_considered()
	{
		var id = await AddTitleAsync(ResolutionState.NoMatch, [Candidate(42), Candidate(17)]);

		var ids = await ExternalIdsAsync(id);

		Assert.Equal((2, 42, null), (ids.Candidates, ids.BestScore, ids.Lookup));
	}

	[Theory]
	[InlineData(BackgroundJobState.Pending, ExternalIdLookupState.Queued)]
	[InlineData(BackgroundJobState.Running, ExternalIdLookupState.Running)]
	[InlineData(BackgroundJobState.Failed, ExternalIdLookupState.Failed)]
	public async Task The_latest_lookup_shows_until_it_succeeds(BackgroundJobState job, ExternalIdLookupState expected)
	{
		var id = await AddTitleAsync(ResolutionState.Unresolved, []);
		await AddJobAsync(id, BackgroundJobState.Succeeded, "older, and done", minutesAgo: 10);
		await AddJobAsync(id, job, "HttpRequestException: 429", minutesAgo: 1);

		Assert.Equal(new ExternalIdLookupDto(expected, "HttpRequestException: 429"), (await ExternalIdsAsync(id)).Lookup);
	}

	[Fact]
	public async Task A_failure_a_later_lookup_made_good_is_not_shown()
	{
		var id = await AddTitleAsync(ResolutionState.NoMatch, []);
		await AddJobAsync(id, BackgroundJobState.Failed, "HttpRequestException: 429", minutesAgo: 10);
		await AddJobAsync(id, BackgroundJobState.Succeeded, null, minutesAgo: 1);

		Assert.Null((await ExternalIdsAsync(id)).Lookup);
	}

	private async Task<ExternalIdsDto> ExternalIdsAsync(Guid id) =>
		(await core.Client.GetFromJsonAsync<TitleDto>($"/titles/{id}", CoreFixture.Json))!.ExternalIds!;

	private async Task<Guid> AddTitleAsync(ResolutionState state, List<ExternalIdCandidate> candidates)
	{
		var id = Guid.NewGuid();
		await using var db = core.NewContext();
		db.Titles.Add(new Title
		{
			Id = id,
			Name = "Котодракон",
			ExternalIds = new ExternalIds { State = state },
			ResolutionCandidates = candidates
		});
		await db.SaveChangesAsync();
		return id;
	}

	private async Task AddJobAsync(Guid titleId, BackgroundJobState state, string? error, int minutesAgo)
	{
		await using var db = core.NewContext();
		var at = DateTime.UtcNow.AddMinutes(-minutesAgo);
		db.BackgroundJobs.Add(new BackgroundJob
		{
			Id = Guid.NewGuid(),
			Kind = BackgroundJobKind.ResolveExternalIds,
			TargetId = titleId,
			State = state,
			Error = error,
			CreatedAt = at,
			NextAttemptAt = at
		});
		await db.SaveChangesAsync();
	}

	private static ExternalIdCandidate Candidate(int score) => new() { AniListId = Random.Shared.Next(), Score = score };
}
