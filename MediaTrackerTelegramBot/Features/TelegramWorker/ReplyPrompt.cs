using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// A message asking for a reply about one title. Its first line opens with words naming what is
/// asked and carries the title's id in a spoiler, so a reply is matched back to both.
/// </summary>
/// <remarks>
/// Each prompt opens differently, so a reply belongs to exactly one handler; a reply to anything
/// else — another message, a prompt without a spoiler, a spoiler holding no id — belongs to none.
/// </remarks>
public sealed record ReplyPrompt(string Opening)
{
	public static readonly ReplyPrompt Rename = new("Rename title ");

	public static readonly ReplyPrompt AddTag = new("Add tag to title ");

	public static readonly ReplyPrompt SetExternalId = new("Set external id for title ");

	/// <summary>The first line, in HTML.</summary>
	public string Heading(Guid titleId) => $"{Opening}<tg-spoiler>{titleId}</tg-spoiler>:";

	/// <summary>The title a reply answers, when it answers this prompt.</summary>
	public Guid? TitleIdOf(Message reply)
	{
		if (reply.ReplyToMessage is not { Text: { } prompt } repliedTo) return null;
		if (!prompt.StartsWith(Opening, StringComparison.CurrentCultureIgnoreCase)) return null;

		if (repliedTo.Entities?.FirstOrDefault(e => e.Type == MessageEntityType.Spoiler) is not { } spoiler)
			return null;

		var end = spoiler.Offset + spoiler.Length;
		if (spoiler.Offset < 0 || end > prompt.Length) return null;

		return Guid.TryParse(prompt[spoiler.Offset..end], out var titleId) ? titleId : null;
	}
}
