using MediaTrackerTelegramBot.Tests.Replay;

namespace MediaTrackerTelegramBot.Tests;

/// <summary>
/// Pins what TelegramWorkerUpdateHandler does today, quirks included, so the refactor has
/// something to be measured against. Only the public entry point is exercised — everything
/// below it is what the refactor is free to move.
/// </summary>
[Collection(nameof(BotDatabaseCollection))]
public sealed class HandlerCharacterizationTests(BotDatabaseFixture database)
{
	private static readonly string FixtureDirectory =
		Path.Combine(AppContext.BaseDirectory, "Fixtures");

	public static TheoryData<string> Fixtures =>
		[.. Directory.EnumerateFiles(FixtureDirectory, "*.json").Select(Path.GetFileName).OfType<string>().Order()];

	[Theory]
	[MemberData(nameof(Fixtures))]
	public async Task Handles(string fixture)
	{
		var session = CapturedSession.Load(Path.Combine(FixtureDirectory, fixture));
		var result = await ReplayHost.ReplayAsync(session, database.ConnectionString);

		await Verify(Snapshot.Build(session, result)).UseParameters(fixture);
	}
}
