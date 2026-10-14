using MediaTrackerContracts.Titles;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Messaging.Buttons;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Titles.Tags;

/// <summary>
/// The message removing a title's tags, one press each. It stays for the next one and is redrawn
/// after every removal, so its buttons are the tags there are; only Close deletes it.
/// </summary>
public sealed class RemoveTagMenu(ReplyMarkupFactory markup)
{
	/// <param name="note">An HTML line saying what the last press did.</param>
	public async Task<(string Text, InlineKeyboardMarkup Markup)> RenderAsync(TitleDto title, DetailsOrigin? origin, string? note = null)
	{
		var text = $"Remove a tag from <b>{Escape(title.DisplayName)}</b>";
		if (title.Tags.Count == 0)
			text += "\n\nNo tags left.";
		if (note is not null)
			text = $"{note}\n\n{text}";

		return (text, await markup.RemoveTagMenuAsync(title, origin));
	}
}
