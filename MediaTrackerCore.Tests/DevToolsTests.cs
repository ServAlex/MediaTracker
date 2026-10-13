using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Notifications;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class DevToolsTests(CoreFixture core)
{
	[Fact]
	public async Task Reset_leaves_nothing_about_a_title_behind()
	{
		var source = new CreateTitleSourceDto("https://t.me/team/1", "team", "team", 1, null, DateTime.UtcNow, ["Name"], [], [], null);
		var response = await core.Client.PostAsJsonAsync("/titles",
			new CreateTitleDto("Created", TitleStatus.NotDecided, [], [], [], [source]), CoreFixture.Json);
		var title = (await response.Content.ReadFromJsonAsync<TitleDto>(CoreFixture.Json))!;

		await using (var db = core.NewContext())
		{
			db.TitleMatchVerdicts.Add(new TitleMatchVerdict
			{
				Id = Guid.NewGuid(),
				TitleAId = Guid.Empty,
				TitleBId = title.Id,
				Verdict = MatchVerdict.NotDuplicate,
				DecidedAt = DateTime.UtcNow
			});
			db.Notifications.Add(new Notification
			{
				Id = Guid.NewGuid(),
				Kind = NotificationKind.DuplicatesDetected,
				Summary = "found",
				CreatedAt = DateTime.UtcNow
			});
			await db.SaveChangesAsync();
		}

		Assert.Equal(HttpStatusCode.NoContent, (await core.Client.PostAsync("/dev/reset", null)).StatusCode);

		await using var after = core.NewContext();
		Assert.Empty(await after.Titles.ToListAsync());
		Assert.Empty(await after.TitleSources.ToListAsync());
		Assert.Empty(await after.TitleMatchVerdicts.ToListAsync());
		Assert.Empty(await after.TitleMatchCandidates.ToListAsync());
		Assert.Empty(await after.TitleMergeRecords.ToListAsync());
		Assert.Empty(await after.Notifications.ToListAsync());
		Assert.Empty(await after.BackgroundJobs.ToListAsync());
	}
}
