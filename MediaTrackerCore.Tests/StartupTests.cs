using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class StartupTests(CoreFixture core)
{
	[Fact]
	public async Task Applies_every_migration_on_start()
	{
		await using var db = core.NewContext();

		Assert.Empty(await db.Database.GetPendingMigrationsAsync());
		Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
	}

	[Fact]
	public async Task Records_when_a_title_was_created()
	{
		var before = DateTime.UtcNow;

		var response = await core.Client.PostAsJsonAsync("/titles",
			new CreateTitleDto("Created", TitleStatus.NotDecided, null, null, null, null, []), CoreFixture.Json);
		var created = (await response.Content.ReadFromJsonAsync<TitleDto>(CoreFixture.Json))!;

		await using var db = core.NewContext();
		var createdAt = (await db.Titles.SingleAsync(t => t.Id == created.Id)).CreatedAt;
		Assert.InRange(createdAt, before.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
	}

	[Fact]
	public async Task Serves_titles()
	{
		var titles = await core.Client.GetFromJsonAsync<List<TitleDto>>("/titles", CoreFixture.Json);

		Assert.NotNull(titles);
	}
}
