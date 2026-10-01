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
	public async Task Serves_titles()
	{
		var titles = await core.Client.GetFromJsonAsync<List<TitleDto>>("/titles", CoreFixture.Json);

		Assert.NotNull(titles);
	}
}
