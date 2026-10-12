using MediaTrackerTelegramBot.DB;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace MediaTrackerTelegramBot.Tests.Replay;

/// <summary>
/// One Postgres for the whole run. The real provider, because the bot's migrations are
/// Npgsql's and a captured session is only faithful against the schema it ran on.
/// </summary>
public sealed class BotDatabaseFixture : IAsyncLifetime
{
	private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18.4-alpine").Build();

	public string ConnectionString => _container.GetConnectionString();

	public async Task InitializeAsync()
	{
		await _container.StartAsync();

		var options = new DbContextOptionsBuilder<BotContext>().UseNpgsql(ConnectionString).Options;
		await using var db = new BotContext(options);
		await db.Database.MigrateAsync();
	}

	public async Task DisposeAsync() => await _container.DisposeAsync();
}

[CollectionDefinition(nameof(BotDatabaseCollection))]
public sealed class BotDatabaseCollection : ICollectionFixture<BotDatabaseFixture>;
