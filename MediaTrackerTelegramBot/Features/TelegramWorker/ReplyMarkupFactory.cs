using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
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

	public Task<InlineKeyboardMarkup> SetStatusMenuAsync(Guid id) =>
		ColumnAsync(
			Enum.GetValues<TitleStatus>(),
			status => (Enum.GetName(status) ?? "noname", new TitleSetStatusData(id, status)));

	public Task<InlineKeyboardMarkup> ListWithStatusAsync(Dictionary<TitleStatus, int> statusCounts) =>
		ColumnAsync(
			Enum.GetValues<TitleStatus>(),
			status => (
				$"{Enum.GetName(status) ?? "noname"} ({statusCounts.GetValueOrDefault(status, 0)})",
				new ListTitlesWithStatusData(status)));

	public Task<InlineKeyboardMarkup> TitleAsync(TitleDto title) =>
		RowAsync([
			("Show details", new TitleDetailsData(title.Id)),
			("Set status ...", new TitleSetStatusShowMenuData(title.Id))
		]);

	/// <param name="candidates">Pending duplicate candidates involving the title.</param>
	/// <param name="verdicts">"Not a duplicate" verdicts involving the title.</param>
	public Task<InlineKeyboardMarkup> TitleDetailsMenuAsync(
		TitleDto title, List<TitleSourceDto> sources, int candidates, int verdicts)
	{
		List<List<(string, ReplyData)>> rows =
			[[("Rename ...", new TitleRenameData(title.Id)), ("Add tag ...", new AddTagData(title.Id))]];

		List<(string, ReplyData)> ids = [];

		// Nothing to approve unless the resolver guessed and no one has confirmed it yet.
		if (title.ExternalIds?.State == ResolutionState.Provisional)
			ids.Add(("Approve ids", new ApproveExternalIdsData(title.Id)));

		// A wrong guess, or none at all, can be overruled until someone has approved the id.
		if (title.ExternalIds?.State != ResolutionState.Approved)
			ids.Add(("Set External ID", new SetExternalIdData(title.Id)));

		if (ids.Count > 0)
			rows.Add(ids);

		rows.Add([("Relations", new TitleRelationsData(title.Id))]);

		if (sources.Count > 1)
			rows.Add([("Select primary source", new PrimarySourceMenuData(title.Id))]);

		if (candidates > 0)
			rows.Add([($"Review duplicate candidates ({candidates})",
				new DuplicatePageData(0, new ReviewScope(title.Id, null)))]);

		if (verdicts > 0)
			rows.Add([($"Not-duplicate verdicts ({verdicts})", new VerdictPageData(0, title.Id))]);

		return KeyboardAsync(rows);
	}

	public Task<InlineKeyboardMarkup> TagSearchesAsync(IEnumerable<string> tags) =>
		ColumnAsync(tags, tag => ($"Search {TagLabel.Shorten(tag)}", new TagSearchData(tag)));

	/// <summary>Labels are numbered to match the message's list, since groups can repeat.</summary>
	public Task<InlineKeyboardMarkup> PrimarySourceMenuAsync(List<TitleSourceDto> sources) =>
		ColumnAsync(
			sources.Select((source, i) => (source, i)),
			entry => (
				$"{entry.i + 1}. {SourceName.Of(entry.source)}{(entry.source.IsPrimary ? " ★" : "")}",
				new SetPrimarySourceData(entry.source.Id)));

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
