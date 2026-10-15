using MediaTrackerTelegramBot.Features.Sources;

namespace MediaTrackerTelegramBot.Tests;

public sealed class LinkSourceTests
{
	[Theory]
	[InlineData("https://www.example.com/anime/1", "https://www.example.com/anime/1", "example.com", "example.com")]
	[InlineData("see example.com/anime/1 there", "https://example.com/anime/1", "example.com", "example.com")]
	[InlineData("https://t.me/shiwa_anime/677", "https://t.me/shiwa_anime/677", "shiwa_anime", "shiwa_anime")]
	[InlineData("https://t.me/c/1506989708/5", "https://t.me/c/1506989708/5", "-1001506989708", "-1001506989708")]
	[InlineData("https://t.me/shiwa_anime", "https://t.me/shiwa_anime", "t.me", "t.me")]
	public void Names_the_source_by_its_site_or_its_telegram_channel(string text, string link, string name, string channel)
	{
		var source = LinkSource.From(text, DateTime.UnixEpoch);

		Assert.Equal((link, name, channel), (source?.Link, source?.ReleaserName, source?.ChannelId));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("not a link")]
	[InlineData("ftp://example.com/file")]
	public void Is_none_without_a_web_address(string? text) =>
		Assert.Null(LinkSource.From(text, DateTime.UnixEpoch));
}
