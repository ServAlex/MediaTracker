using MediaTracker.Ai.ReleaseParsing;
using MediaTrackerContracts.TitleSources;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Forwarded;

/// <summary>
/// Turns a forwarded post plus what the model made of it into a title source. Pure: the only part
/// of handling a forward that does no I/O.
/// </summary>
public static class ReleaseSource
{
	public static CreateTitleSourceDto From(Message message, Chat originChat, int messageId, ParsedRelease parsed)
	{
		var text = message.Text ?? message.Caption;

		return new CreateTitleSourceDto(
			$"https://t.me/{originChat.Username}/{messageId}",
			ChannelName(originChat),
			originChat.Username!,
			parsed.Season,
			parsed.Year,
			message.ForwardDate ?? message.Date,
			[.. parsed.Names],
			text is null
				? []
				: [.. Entities(message).Where(e => e.Type == MessageEntityType.TextLink).Select(e => e.Url ?? "")],
			[.. parsed.Tags],
			text);
	}

	public static string ChannelName(Chat originChat) => originChat.Title ?? originChat.Username!;

	private static List<MessageEntity> Entities(Message message) => message switch
	{
		{ CaptionEntities: { } entities } => [..entities],
		{ Entities: { } entities } => [..entities],
		_ => []
	};
}
