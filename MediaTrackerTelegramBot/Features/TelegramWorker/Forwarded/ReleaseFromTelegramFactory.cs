using MediaTracker.Ai.ReleaseParsing;
using MediaTrackerTelegramBot.Models;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Forwarded;

/// <summary>
/// Turns a forwarded post plus whatever the model made of it into a release. Pure: the
/// only part of handling a forward that does no I/O.
/// </summary>
public static class ReleaseFromTelegramFactory
{
	public static ReleaseFromTelegram Create(Message message, Chat originChat, int messageId, ParsedRelease? parsed)
	{
		var link = OriginalMessageLink(originChat, messageId);
		var text = message.Text ?? message.Caption;

		string? parsedTitle = null;
		List<string> parsedAlternativeNames = [];
		// The model can answer with no names at all; that is a parse that yielded nothing,
		// not a title called "".
		if (parsed is not null && parsed.Names.Count > 0)
		{
			var names = parsed.Names.Select(n => parsed.Season > 1 ? $"{n}, {parsed.Season} сезон" : n).ToList();
			parsedTitle = names[0];
			parsedAlternativeNames = parsed.Names.Count > 1 ? names[1..] : [];
		}

		return new ReleaseFromTelegram
		{
			Title = parsedTitle ?? FallbackTitle(message, link),
			SeasonNumber = parsed?.Season ?? 1,
			AlternativeNames = parsedAlternativeNames,
			PostLink = link,
			ChannelId = originChat.Username!,
			ChannelName = ChannelName(originChat),
			Tags = parsed?.Tags.ToList() ??
				(text is null ? [] :
				Entities(message)
				.Where(e => e.Type == MessageEntityType.Hashtag)
				.Select(e => EntityText(text, e))
				.ToList()),
			Links = text is null ? [] :
				Entities(message)
				.Where(e => e.Type == MessageEntityType.TextLink)
				.Select(e => e.Url ?? "")
				.ToList(),
			ForwardedDate = message.Date,
			OriginalDate = message.ForwardDate ?? message.Date,
		};
	}

	public static string ChannelName(Chat originChat) => originChat.Title ?? originChat.Username!;

	/// <summary>Without a parsed name, the first hashtag stands in; failing that, the link.</summary>
	private static string FallbackTitle(Message message, string backupValue)
	{
		var text = message.Text ?? message.Caption;

		var firstHashtag = Entities(message).FirstOrDefault(e => e.Type == MessageEntityType.Hashtag);

		if (firstHashtag is null || text is null)
		{
			return backupValue;
		}

		return EntityText(text, firstHashtag)[1..].Replace('_', ' ');
	}

	private static List<MessageEntity> Entities(Message message) => message switch
	{
		{ CaptionEntities: { } entities } => [..entities],
		{ Entities: { } entities } => [..entities],
		_ => []
	};

	private static string OriginalMessageLink(Chat originChat, int messageId) =>
		$"https://t.me/{originChat.Username}/{messageId}";

	private static string EntityText(string text, MessageEntity entity) =>
		text.Substring(entity.Offset, entity.Length);
}
