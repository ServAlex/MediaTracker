using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Entities;
using MediaTrackerTelegramBot.Features.TelegramWorker;
using MediaTrackerTelegramBot.Tests.Replay;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerTelegramBot.Tests;

[Collection(nameof(BotDatabaseCollection))]
public sealed class CallbackDataCacheSweeperTests(BotDatabaseFixture database)
{
	[Fact]
	public async Task Removes_only_the_entries_that_have_expired()
	{
		var options = new DbContextOptionsBuilder<BotContext>().UseNpgsql(database.ConnectionString).Options;
		await using var dbContext = new BotContext(options);

		await dbContext.Database.ExecuteSqlRawAsync("""TRUNCATE "CallbackDataCache";""");
		var live = Entry(DateTime.UtcNow.AddDays(1));
		dbContext.CallbackDataCache.AddRange(Entry(DateTime.UtcNow.AddDays(-1)), live);
		await dbContext.SaveChangesAsync();

		var removed = await CallbackDataCacheSweeper.SweepAsync(dbContext, CancellationToken.None);

		Assert.Equal(1, removed);
		Assert.Equal([live.Id], await dbContext.CallbackDataCache.Select(e => e.Id).ToListAsync());
	}

	private static CallbackDataCache Entry(DateTime expiresAt) =>
		new() { Id = Guid.NewGuid(), Payload = "{}", ExpiresAt = expiresAt };
}
