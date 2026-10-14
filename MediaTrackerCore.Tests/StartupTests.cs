using Microsoft.Extensions.DependencyInjection;
using MediaTrackerCore.Infrastructure;
using MediaTrackerCore.DB;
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
	public void Fails_to_start_when_the_migrations_cannot_be_applied()
	{
		using var services = new ServiceCollection()
			.AddDbContext<CoreContext>(o => o.UseNpgsql("Host=127.0.0.1;Port=1;Timeout=1", b => b.MigrationsAssembly("MediaTrackerCore.DB")))
			.BuildServiceProvider();

		Assert.ThrowsAny<Exception>(() => DatabaseMigration.ApplyDatabaseMigrations(services));
	}

	[Fact]
	public async Task Records_when_a_title_was_created()
	{
		var before = DateTime.UtcNow;

		var response = await core.Client.PostAsJsonAsync("/titles",
			new CreateTitleDto("Created", TitleStatus.NotDecided, [], [], [], []), CoreFixture.Json);
		var created = (await response.Content.ReadFromJsonAsync<TitleDto>(CoreFixture.Json))!;

		await using var db = core.NewContext();
		var createdAt = (await db.Titles.SingleAsync(t => t.Id == created.Id)).CreatedAt;
		Assert.InRange(createdAt, before.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
	}
}
