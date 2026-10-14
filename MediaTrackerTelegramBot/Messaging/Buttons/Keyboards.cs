using MediaTrackerTelegramBot.DB;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Messaging.Buttons;

/// <summary>
/// Turns rows of buttons into an inline keyboard. Every button carries a <see cref="ReplyData"/> encoded by
/// <see cref="ReplyDataCodec"/>; those too large for callback_data become
/// <see cref="DB.Entities.CallbackDataCache"/> rows, written once per keyboard rather than once per button.
/// </summary>
public sealed class Keyboards(BotContext dbContext)
{
	public Task<InlineKeyboardMarkup> KeyboardAsync(List<List<(string Text, ReplyData Data)>> rows) =>
		SaveAsync([.. rows.Select(row => (List<InlineKeyboardButton>)[.. row.Select(Button)])]);

	/// <summary>One button a row.</summary>
	public Task<InlineKeyboardMarkup> ColumnAsync(IEnumerable<(string Text, ReplyData Data)> buttons) =>
		SaveAsync([.. buttons.Select(button => (List<InlineKeyboardButton>)[Button(button)])]);

	public Task<InlineKeyboardMarkup> RowAsync(List<(string Text, ReplyData Data)> buttons) =>
		SaveAsync([[.. buttons.Select(Button)]]);

	private InlineKeyboardButton Button((string Text, ReplyData Data) button) =>
		InlineKeyboardButton.WithCallbackData(button.Text, ReplyDataCodec.Encode(button.Data, dbContext));

	private async Task<InlineKeyboardMarkup> SaveAsync(List<List<InlineKeyboardButton>> rows)
	{
		// One write for the whole keyboard; a no-op when every button fitted inline.
		await dbContext.SaveChangesAsync();

		return new InlineKeyboardMarkup(rows);
	}
}
