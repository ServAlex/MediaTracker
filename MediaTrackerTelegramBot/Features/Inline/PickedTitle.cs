using MediaTrackerContracts.Titles;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Inline;

/// <summary>
/// A title picked from the "%" suggestions posts its name and its id in a spoiler, so what was
/// picked is known exactly, not searched for again by a name several seasons share.
/// </summary>
public static class PickedTitle
{
	public static string Html(TitleDto title) =>
		$"<b>{Escape(title.DisplayName)}</b> <tg-spoiler>{ShortId.Write(title.Id)}</tg-spoiler>";

	public static Guid? Of(Message message)
	{
		if (message.Text is not { } text) return null;

		return message.Entities?
			.Where(e => e.Type == MessageEntityType.Spoiler && e.Offset >= 0 && e.Offset + e.Length <= text.Length)
			.Select(e => ShortId.Read(text.Substring(e.Offset, e.Length)))
			.FirstOrDefault(id => id is not null);
	}
}
