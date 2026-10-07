using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Inline;

/// <summary>Puts "@bot " in the input, so typing a name or #tag brings up suggestions.</summary>
public static class SearchButton
{
	public static InlineKeyboardMarkup Keyboard =>
		new(InlineKeyboardButton.WithSwitchInlineQueryCurrentChat("🔍 Search", ""));
}
