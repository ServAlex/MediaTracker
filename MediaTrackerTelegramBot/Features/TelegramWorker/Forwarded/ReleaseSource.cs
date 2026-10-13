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
	/// <param name="parsed">Null, or without names, when the model found nothing usable.</param>
	public static CreateTitleSourceDto From(Message message, Chat originChat, int messageId, ParsedRelease? parsed)
	{
		var text = message.Text ?? message.Caption;

		return new CreateTitleSourceDto(
			Link(originChat, messageId),
			ChannelName(originChat),
			originChat.Username ?? originChat.Id.ToString(),
			parsed?.Season ?? 1,
			parsed?.Year,
			message.ForwardDate ?? message.Date,
			[.. parsed?.Names ?? []],
			text is null ? [] : [.. Entities(message).Where(e => e.Type == MessageEntityType.TextLink).Select(e => e.Url ?? "")],
			parsed is not null ? [.. parsed.Tags] : [.. Hashtags(message)],
			text);
	}

	/// <summary>
	/// The first parsed name. Without one, the first hashtag stands in, failing that the link: a
	/// title named so can still be found, and given its external id by hand.
	/// </summary>
	public static string Name(Message message, CreateTitleSourceDto source) =>
		source.Names.FirstOrDefault()
		?? Hashtags(message).FirstOrDefault()?[1..].Replace('_', ' ')
		?? source.Link!;

	public static string ChannelName(Chat originChat) => originChat.Title ?? originChat.Username!;

	/// <summary>A chat without a public username is linked by its id, less the -100 a channel's carries; it opens for members.</summary>
	private static string Link(Chat chat, int messageId)
	{
		if (chat.Username is { } username) return $"https://t.me/{username}/{messageId}";

		var id = chat.Id.ToString();
		return $"https://t.me/c/{(id.StartsWith("-100") ? id[4..] : id.TrimStart('-'))}/{messageId}";
	}

	private static IEnumerable<string> Hashtags(Message message)
	{
		if ((message.Text ?? message.Caption) is not { } text) return [];

		return Entities(message)
			.Where(e => e.Type == MessageEntityType.Hashtag)
			.Select(e => text.Substring(e.Offset, e.Length));
	}

	private static List<MessageEntity> Entities(Message message) => message switch
	{
		{ CaptionEntities: { } entities } => [.. entities],
		{ Entities: { } entities } => [.. entities],
		_ => []
	};
}
