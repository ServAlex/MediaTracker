using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

/// <summary>
/// An edit to what matching reads queues resolution when the id is unapproved — detection follows
/// it — and detection directly when the id is approved.
/// </summary>
[Collection(nameof(CoreCollection))]
public sealed class MatchingInputChangedTests(CoreFixture core)
{
	[Theory]
	[InlineData(false, BackgroundJobKind.ResolveExternalIds)]
	[InlineData(true, BackgroundJobKind.DetectDuplicates)]
	public async Task Renaming_only_the_name(bool approved, BackgroundJobKind expected)
	{
		var title = await AddTitleAsync(approved);

		await core.Client.PostAsJsonAsync($"/titles/{title.Id}/name", new RenameTitleDto("Renamed"), CoreFixture.Json);

		Assert.Equal([expected], await QueuedAsync(title.Id));
	}

	[Theory]
	[InlineData(false, BackgroundJobKind.ResolveExternalIds)]
	[InlineData(true, BackgroundJobKind.DetectDuplicates)]
	public async Task Adding_a_source(bool approved, BackgroundJobKind expected)
	{
		var title = await AddTitleAsync(approved);

		await core.Client.PostAsJsonAsync($"/titles/{title.Id}/sources",
			new CreateTitleSourceDto("https://t.me/team/2", "team", "team", 1, null, DateTime.UtcNow, ["Another"], [], [], null), CoreFixture.Json);

		Assert.Equal([expected], await QueuedAsync(title.Id));
	}

	[Theory]
	[InlineData(false, BackgroundJobKind.ResolveExternalIds)]
	[InlineData(true, BackgroundJobKind.DetectDuplicates)]
	public async Task Reparsing_a_source(bool approved, BackgroundJobKind expected)
	{
		var title = await AddTitleAsync(approved);

		await core.Client.PostAsJsonAsync($"/title-sources/{title.Sources[0].Id}/parsed",
			new ParsedSourceDto(["Found again"], 2, 2026, ["#again"]), CoreFixture.Json);

		Assert.Equal([expected], await QueuedAsync(title.Id));
	}

	[Fact]
	public async Task Pointing_a_source_at_a_newer_post_queues_nothing()
	{
		var title = await AddTitleAsync(approved: true);

		await core.Client.PostAsJsonAsync($"/title-sources/{title.Sources[0].Id}/post",
			new SourcePostDto("https://elsewhere", "renamed team", DateTime.UtcNow), CoreFixture.Json);

		Assert.Empty(await QueuedAsync(title.Id));
	}

	[Fact]
	public async Task Deleting_a_source_queues_nothing()
	{
		var title = await AddTitleAsync(approved: true, sources: 2);

		await core.Client.DeleteAsync($"/title-sources/{title.Sources[0].Id}");

		Assert.Empty(await QueuedAsync(title.Id));
	}

	[Fact]
	public async Task Promoting_a_source_queues_nothing()
	{
		var title = await AddTitleAsync(approved: true, sources: 2);

		await core.Client.PostAsync($"/title-sources/{title.Sources[1].Id}/promote", null);

		Assert.Empty(await QueuedAsync(title.Id));
	}

	private async Task<List<BackgroundJobKind>> QueuedAsync(Guid titleId)
	{
		await using var db = core.NewContext();
		return await db.BackgroundJobs
			.Where(j => j.TargetId == titleId && j.State == BackgroundJobState.Pending)
			.Select(j => j.Kind)
			.ToListAsync();
	}

	private async Task<Title> AddTitleAsync(bool approved, int sources = 1)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = "Edited",
			ExternalIds = new ExternalIds
			{
				AniListId = Random.Shared.Next(100_000, int.MaxValue),
				State = approved ? ResolutionState.Approved : ResolutionState.Provisional
			},
			Sources = [.. Enumerable.Range(0, sources).Select(i => new TitleSource
			{
				Id = Guid.NewGuid(),
				IsPrimary = i == 0,
				Names = ["Edited"],
				Tags = ["#tag"],
				Link = $"https://t.me/team/{i}",
				ReleaserName = "team",
				ChannelId = "team",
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
