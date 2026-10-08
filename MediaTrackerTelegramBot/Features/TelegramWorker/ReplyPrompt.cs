using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// A message asking for a reply about one title or several. Its first line opens with words naming
/// what is asked and carries the titles' ids in a spoiler, comma-separated, so a reply is matched
/// back to both.
/// </summary>
/// <remarks>
/// Each prompt opens differently, so a reply belongs to exactly one handler; a reply to anything
/// else — another message, a prompt without a spoiler, a spoiler holding no id — belongs to none.
/// </remarks>
public sealed record ReplyPrompt(string Opening)
{
	public static readonly ReplyPrompt Rename = new("Rename title ");

	public static readonly ReplyPrompt AddTag = new("Add tag to title ");

	public static readonly ReplyPrompt Absorb = new("Find a duplicate for title ");

	public static readonly ReplyPrompt SetExternalId = new("Set external id for title ");

	/// <summary>The first line, in HTML. Ids are short, so a list of them stays short too.</summary>
	public string Heading(params IEnumerable<Guid> titleIds) =>
		$"{Opening}<tg-spoiler>{string.Join(",", titleIds.Select(ShortId.Write))}</tg-spoiler>:";

	/// <summary>The titles a reply answers, when it answers this prompt.</summary>
	public IReadOnlyList<Guid>? TitleIdsOf(Message reply)
	{
		if (reply.ReplyToMessage is not { Text: { } prompt } repliedTo) return null;
		if (!prompt.StartsWith(Opening, StringComparison.CurrentCultureIgnoreCase)) return null;

		if (repliedTo.Entities?.FirstOrDefault(e => e.Type == MessageEntityType.Spoiler) is not { } spoiler)
			return null;

		var end = spoiler.Offset + spoiler.Length;
		if (spoiler.Offset < 0 || end > prompt.Length) return null;

		List<Guid> ids = [];
		foreach (var raw in prompt[spoiler.Offset..end].Split(','))
		{
			// Prompts sent before ids were shortened hold one full Guid.
			if ((ShortId.Read(raw) ?? (Guid.TryParse(raw, out var full) ? full : null)) is not { } id) return null;
			ids.Add(id);
		}

		return ids;
	}
}
