using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Features.Releases;

namespace MediaTrackerTelegramBot.Tests;

public sealed class ReleaseSourceTests
{
	[Theory]
	[InlineData("shiwa_anime", -1001234567890, "https://t.me/shiwa_anime/5", "shiwa_anime")]
	[InlineData(null, -1001506989708, "https://t.me/c/1506989708/5", "-1001506989708")]
	public void Links_the_post_by_username_else_by_chat_id(string? username, long chatId, string link, string channelId)
	{
		var chat = new Chat { Id = chatId, Type = ChatType.Channel, Title = "a list", Username = username };
		var message = new Message { Text = "post", Date = DateTime.UtcNow };

		var source = ReleaseSource.From(message, chat, 5, parsed: null);

		Assert.Equal(link, source.Link);
		Assert.Equal(channelId, source.ChannelId);
		Assert.Equal("a list", source.ReleaserName);
	}

	[Theory]
	[InlineData("mediareser", -1003992941498, "https://t.me/mediareser")]
	[InlineData(null, -1003992941498, "https://t.me/c/3992941498")]
	public void Links_a_group_post_by_its_group(string? username, long chatId, string link)
	{
		var chat = new Chat { Id = chatId, Type = ChatType.Supergroup, Title = "a group", Username = username };
		var message = new Message { Text = "post", Date = DateTime.UtcNow };

		var source = ReleaseSource.From(message, chat, messageId: null, parsed: null);

		Assert.Equal(link, source.Link);
		Assert.False(ReleaseSource.LinksPost(source));
		Assert.True(ReleaseSource.LinksPost(ReleaseSource.From(message, chat, 5, parsed: null)));
	}
}
