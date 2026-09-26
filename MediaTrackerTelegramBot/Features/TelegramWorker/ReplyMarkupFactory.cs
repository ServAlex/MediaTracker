using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// Builds the inline keyboards. Every button carries a <see cref="ReplyData"/> encoded by
/// <see cref="ReplyDataCodec"/>; those too large for callback_data become
/// <see cref="DB.Entities.CallbackDataCache"/> rows, written once per keyboard rather than
/// once per button.
/// </summary>
public sealed class ReplyMarkupFactory(BotContext dbContext)
{
	public Task<InlineKeyboardMarkup> SetChatRoleAsync() =>
		ColumnAsync(Enum.GetValues<ChatRole>(), role => (Enum.GetName(role) ?? "noname", new SetRoleData(role)));

	public Task<InlineKeyboardMarkup> SetStatusMenuAsync(Guid id, string name, TitleStatus was) =>
		ColumnAsync(
			Enum.GetValues<TitleStatus>(),
			status => (Enum.GetName(status) ?? "noname", new TitleSetStatusData(id, status, was, name)));

	public Task<InlineKeyboardMarkup> ListWithStatusAsync(Dictionary<TitleStatus, int> statusCounts) =>
		ColumnAsync(
			Enum.GetValues<TitleStatus>(),
			status => (
				$"{Enum.GetName(status) ?? "noname"} ({statusCounts.GetValueOrDefault(status, 0)})",
				new ListTitlesWithStatusData(status)));

	public Task<InlineKeyboardMarkup> TitleAsync(TitleDto title) =>
		RowAsync([
			("Show details", new TitleDetailsData(title.Id)),
			("Set status ...", new TitleSetStatusShowMenuData(title.Id, title.Name, title.Status))
		]);

	public Task<InlineKeyboardMarkup> TitleDetailsMenuAsync(TitleDto title)
	{
		List<(string, ReplyData)> buttons =
			[("Rename ...", new TitleRenameData(title.Id, title.Name, title.MainSourceLink))];

		// Nothing to approve unless the resolver guessed and no one has confirmed it yet.
		if (title.ExternalIds?.State == ResolutionState.Provisional)
			buttons.Add(("Approve ids", new ApproveExternalIdsData(title.Id)));

		return RowAsync(buttons);
	}

	public Task<InlineKeyboardMarkup> KeyboardAsync(List<List<(string Text, ReplyData Data)>> rows) =>
		SaveAsync([.. rows.Select(row => (List<InlineKeyboardButton>)[.. row.Select(Button)])]);

	private Task<InlineKeyboardMarkup> ColumnAsync<T>(
		IEnumerable<T> values,
		Func<T, (string Text, ReplyData Data)> button) =>
		SaveAsync([.. values.Select(value => (List<InlineKeyboardButton>)[Button(button(value))])]);

	private Task<InlineKeyboardMarkup> RowAsync(List<(string Text, ReplyData Data)> buttons) =>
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
