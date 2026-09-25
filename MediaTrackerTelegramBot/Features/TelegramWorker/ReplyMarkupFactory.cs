using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// Builds the inline keyboards. Every button carries a <see cref="ReplyData"/> encoded by
/// <see cref="ReplyDataCodec"/>, which is why this needs the database.
/// </summary>
/// <remarks>
/// Buttons are encoded one after another, never through Task.WhenAll: a payload too large
/// for callback_data is written to <see cref="DB.Entities.CallbackDataCache"/>, and
/// overlapping writes on one DbContext throw.
/// </remarks>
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

	public async Task<InlineKeyboardMarkup> TitleAsync(TitleDto title) =>
		new(await RowAsync([
			("Show details", new TitleDetailsData(title.Id)),
			("Set status ...", new TitleSetStatusShowMenuData(title.Id, title.Name, title.Status))
		]));

	public async Task<InlineKeyboardMarkup> TitleDetailsMenuAsync(TitleDto title)
	{
		List<(string, ReplyData)> buttons =
			[("Rename ...", new TitleRenameData(title.Id, title.Name, title.MainSourceLink))];

		// Nothing to approve unless the resolver guessed and no one has confirmed it yet.
		if (title.ExternalIds?.State == ResolutionState.Provisional)
			buttons.Add(("Approve ids", new ApproveExternalIdsData(title.Id)));

		return new InlineKeyboardMarkup(await RowAsync(buttons));
	}

	private async Task<InlineKeyboardMarkup> ColumnAsync<T>(
		IEnumerable<T> values,
		Func<T, (string Text, ReplyData Data)> button)
	{
		var rows = new List<List<InlineKeyboardButton>>();

		foreach (var value in values)
			rows.Add([.. await RowAsync([button(value)])]);

		return new InlineKeyboardMarkup(rows);
	}

	private async Task<List<InlineKeyboardButton>> RowAsync(List<(string Text, ReplyData Data)> buttons)
	{
		var row = new List<InlineKeyboardButton>();

		foreach (var (text, data) in buttons)
			row.Add(InlineKeyboardButton.WithCallbackData(text, await ReplyDataCodec.EncodeAsync(data, dbContext)));

		return row;
	}
}
