using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class SplitSourceTests(CoreFixture core)
{
	[Fact]
	public async Task The_source_becomes_a_new_title_looked_up_afresh_and_the_rest_stays()
	{
		var title = await AddTitleAsync();
		var wrong = title.Sources[1];

		var response = await SplitAsync(wrong.Id);

		Assert.Equal(HttpStatusCode.Created, response.StatusCode);
		var split = (await response.Content.ReadFromJsonAsync<TitleDto>(CoreFixture.Json))!;
		Assert.Equal(("Wrongly joined", TitleStatus.NotDecided, ResolutionState.Unresolved, 1),
			(split.Name, split.Status, split.ExternalIds.State, split.SourceCount));

		await using var db = core.NewContext();
		var moved = await db.TitleSources.SingleAsync(s => s.Id == wrong.Id);
		Assert.Equal((split.Id, true), (moved.TitleId, moved.IsPrimary));
		var kept = await db.Titles.Include(t => t.Sources).SingleAsync(t => t.Id == title.Id);
		Assert.Equal([title.Sources[0].Id], kept.Sources.Select(s => s.Id));
		Assert.Equal((ResolutionState.Approved, TitleStatus.Watching), (kept.ExternalIds.State, kept.Status));
		Assert.Equal([BackgroundJobKind.ResolveExternalIds], await QueuedAsync(db, split.Id));
		Assert.Equal([BackgroundJobKind.DetectDuplicates], await QueuedAsync(db, title.Id));
	}

	[Fact]
	public async Task The_two_are_recorded_as_not_duplicates()
	{
		var title = await AddTitleAsync();

		var split = (await (await SplitAsync(title.Sources[1].Id)).Content.ReadFromJsonAsync<TitleDto>(CoreFixture.Json))!;

		var (a, b) = PairOrder.Of(title.Id, split.Id);
		await using var db = core.NewContext();
		var verdict = await db.TitleMatchVerdicts.SingleAsync(v => v.TitleAId == a && v.TitleBId == b);
		Assert.Equal((MatchVerdict.NotDuplicate, "test"), (verdict.Verdict, verdict.DecidedBy));
	}

	[Fact]
	public async Task The_main_source_and_an_unknown_one_are_refused()
	{
		var title = await AddTitleAsync();

		Assert.Equal(HttpStatusCode.Conflict, (await SplitAsync(title.Sources[0].Id)).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await SplitAsync(Guid.NewGuid())).StatusCode);
	}

	private Task<HttpResponseMessage> SplitAsync(Guid sourceId) =>
		core.Client.PostAsJsonAsync($"/title-sources/{sourceId}/split", new SplitSourceDto("test"), CoreFixture.Json);

	private static Task<List<BackgroundJobKind>> QueuedAsync(CoreContext db, Guid titleId) =>
		db.BackgroundJobs
			.Where(j => j.TargetId == titleId && j.State == BackgroundJobState.Pending)
			.Select(j => j.Kind)
			.ToListAsync();

	private async Task<Title> AddTitleAsync()
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = "Owner",
			Status = TitleStatus.Watching,
			ExternalIds = new ExternalIds { AniListId = Random.Shared.Next(100_000, int.MaxValue), State = ResolutionState.Approved },
			Sources = [Source("Owner", primary: true), Source("Wrongly joined", primary: false)]
		};

		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title;
	}

	private static TitleSource Source(string name, bool primary) => new()
	{
		Id = Guid.NewGuid(),
		IsPrimary = primary,
		Names = [name],
		Tags = [],
		Link = $"https://t.me/team/{Guid.NewGuid():N}",
		ReleaserName = "team",
		ChannelId = "team",
		RegisteredDate = DateTime.UtcNow,
		OriginalDate = DateTime.UtcNow
	};
}
