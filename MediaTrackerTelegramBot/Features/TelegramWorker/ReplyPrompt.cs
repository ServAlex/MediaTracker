using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// A message asking for a reply about one title or several. Its first line opens with words naming
/// what is asked and carries the titles' ids in a spoiler, comma-separated, so a reply is matched
/// back to both. After a '|' it may also say where it was asked from (<see cref="PromptOrigin"/>).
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
	public string Heading(params IEnumerable<Guid> titleIds) => Heading(titleIds, null);

	/// <param name="origin">The details message the prompt was asked from, to answer there.</param>
	public string Heading(IEnumerable<Guid> titleIds, PromptOrigin? origin)
	{
		var spoiler = string.Join(",", titleIds.Select(ShortId.Write));
		if (origin is not null)
			spoiler += $"|{origin.MessageId}" + (origin.In is { } position ? $"|{string.Join(":", position.Values)}" : "");

		return $"{Opening}<tg-spoiler>{TelegramHtml.Escape(spoiler)}</tg-spoiler>:";
	}

	/// <summary>The titles a reply answers, when it answers this prompt.</summary>
	public IReadOnlyList<Guid>? TitleIdsOf(Message reply)
	{
		if (Spoiler(reply) is not { } spoiler) return null;

		List<Guid> ids = [];
		foreach (var raw in spoiler.Split('|', 2)[0].Split(','))
		{
			if (ShortId.Read(raw) is not { } id) return null;
			ids.Add(id);
		}

		return ids;
	}

	/// <summary>Where the prompt was asked from, when it says.</summary>
	public PromptOrigin? OriginOf(Message reply) =>
		Spoiler(reply)?.Split('|', 3) switch
		{
			[_, var message] when int.TryParse(message, out var id) => new PromptOrigin(id, null),
			[_, var message, var position] when int.TryParse(message, out var id) && ListPosition.Parse(position) is { } at =>
				new PromptOrigin(id, at),
			_ => null
		};

	private string? Spoiler(Message reply)
	{
		if (reply.ReplyToMessage is not { Text: { } prompt } repliedTo) return null;
		if (!prompt.StartsWith(Opening, StringComparison.CurrentCultureIgnoreCase)) return null;

		if (repliedTo.Entities?.FirstOrDefault(e => e.Type == MessageEntityType.Spoiler) is not { } spoiler)
			return null;

		var end = spoiler.Offset + spoiler.Length;
		return spoiler.Offset < 0 || end > prompt.Length ? null : prompt[spoiler.Offset..end];
	}
}

/// <summary>A details message a prompt was asked from, and where in a list that message was.</summary>
public sealed record PromptOrigin(int MessageId, ListPosition? In);
