using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Features.TelegramWorker;

namespace MediaTrackerTelegramBot.Tests;

public sealed class ExternalIdLinkParserTests
{
	[Theory]
	[InlineData("https://anilist.co/anime/186863/Neko-to-Ryuu/", ExternalIdSource.AniList, 186863)]
	[InlineData("https://myanimelist.net/anime/59970/Neko_to_Ryuu", ExternalIdSource.MyAnimeList, 59970)]
	[InlineData("https://anidb.net/anime/19011", ExternalIdSource.AniDb, 19011)]
	[InlineData("anidb.net/a19011", ExternalIdSource.AniDb, 19011)]
	[InlineData("https://anidb.net/perl-bin/animedb.pl?show=anime&aid=19011", ExternalIdSource.AniDb, 19011)]
	public void Reads_the_database_and_id(string link, ExternalIdSource source, int id) =>
		Assert.Equal((source, id), ExternalIdLinkParser.Parse(link));

	[Theory]
	[InlineData("186863")]
	[InlineData("https://anilist.co/manga/30013")]
	[InlineData("https://anidb.net/character/123")]
	[InlineData("https://example.com/anime/1")]
	public void Ignores_anything_else(string text) =>
		Assert.Null(ExternalIdLinkParser.Parse(text));
}
