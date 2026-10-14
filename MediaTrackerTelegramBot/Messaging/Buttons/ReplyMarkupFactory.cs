using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Features.Duplicates;
using MediaTrackerTelegramBot.Features.Titles.Tags;

namespace MediaTrackerTelegramBot.Messaging.Buttons;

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

	/// <param name="origin">The details the menu was opened from, which the status picked redraws.</param>
	public Task<InlineKeyboardMarkup> SetStatusMenuAsync(Guid id, DetailsOrigin? origin = null) =>
		ColumnAsync(
			Enum.GetValues<TitleStatus>(),
			status => (Enum.GetName(status) ?? "noname", new TitleSetStatusData(id, status, origin)));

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
	/// <param name="from">The list the details were opened from: the id buttons come back to it.</param>
	/// <param name="footer">A last row, the steps through that list.</param>
	public Task<InlineKeyboardMarkup> TitleDetailsMenuAsync(
		TitleDto title, List<TitleSourceDto> sources, int candidates, int verdicts,
		ListPosition? from = null, List<(string Text, ReplyData Data)>? footer = null)
	{
		List<List<(string, ReplyData)>> rows =
		[
			[("Set status ...", new DetailsSetStatusMenuData(title.Id, from))],
			[("Rename ...", new TitleRenameData(title.Id, from)), ("Add tag ...", new AddTagData(title.Id, from))]
		];

		List<(string, ReplyData)> ids = [];

		// Nothing to approve unless the resolver guessed and no one has confirmed it yet.
		if (title.ExternalIds.State == ResolutionState.Provisional)
			ids.Add(("Approve ids", new ApproveExternalIdsData(title.Id, from)));

		// A wrong guess, or none at all, can be overruled until someone has approved the id.
		if (title.ExternalIds.State != ResolutionState.Approved)
			ids.Add(("Set External ID", new SetExternalIdData(title.Id, from)));

		if (ids.Count > 0)
			rows.Add(ids);

		rows.Add([("Extras", new TitleExtrasData(title.Id, from))]);

		if (sources.Count > 1)
			rows.Add([("Select primary source", new PrimarySourceMenuData(title.Id, from))]);

		if (candidates > 0)
			rows.Add([($"Review duplicate candidates ({candidates})",
				new DuplicateReviewStartData(new ReviewScope(title.Id, null)))]);

		if (verdicts > 0)
			rows.Add([($"Not-duplicate verdicts ({verdicts})", new VerdictReviewStartData(title.Id))]);

		if (footer is not null)
			rows.Add(footer);

		return KeyboardAsync(rows);
	}

	/// <summary>A search per tag, removing one, reparsing a source, then finding a duplicate by hand.</summary>
	/// <param name="origin">The details the menu was opened from, which a tag removed or a source reparsed redraws.</param>
	public Task<InlineKeyboardMarkup> ExtrasMenuAsync(TitleDto title, int sources, DetailsOrigin origin)
	{
		List<(string Text, ReplyData Data)> buttons =
			[.. title.Tags.Sorted().Select(tag => (TagLabel.Shorten(tag), (ReplyData)new TagSearchData(tag)))];
		if (buttons.Count > 0)
			buttons.Add(("Remove tag ...", new RemoveTagMenuData(title.Id, origin)));
		if (sources > 0)
			buttons.Add(("Reparse source ...", new ReparseMenuData(title.Id, origin)));
		buttons.Add(("Find duplicate to absorb", new AbsorbPromptData(title.Id)));

		return ColumnAsync(buttons, button => button);
	}

	private const string Remove = "Remove ";

	/// <param name="origin">See <see cref="ExtrasMenuAsync"/>.</param>
	public Task<InlineKeyboardMarkup> RemoveTagMenuAsync(TitleDto title, DetailsOrigin? origin) =>
		ColumnAsync(
			[
				.. title.Tags.Sorted().Select(tag =>
					($"{Remove}{TagLabel.Shorten(tag, TagLabel.MaxLength - Remove.Length)}", (ReplyData)new RemoveTagData(title.Id, tag, origin))),
				("Close", new CloseMessageData())
			],
			button => button);

	/// <summary>Numbered as <see cref="TitlePair"/> lists them: 1 the title asked about, 2 the one picked.</summary>
	/// <param name="promptId">The prompt the pick answered, which every way out of this deletes.</param>
	public Task<InlineKeyboardMarkup> MergeConfirmationAsync(TitlePair pair, int promptId) =>
		KeyboardAsync(
		[
			[
				("Merge 1 ← 2", new TitleMergeData(pair.Second.Id, pair.First.Id, promptId)),
				("Merge 1 → 2", new TitleMergeData(pair.First.Id, pair.Second.Id, promptId))
			],
			MergeDetailsRow(pair.First.Id, pair.Second.Id),
			[("Cancel", new TitleMergeCancelData(pair.First.Id, pair.Second.Id, promptId))]
		]);

	public Task<InlineKeyboardMarkup> MergeCanceledAsync(Guid first, Guid second) =>
		KeyboardAsync([MergeDetailsRow(first, second)]);

	private static List<(string Text, ReplyData Data)> MergeDetailsRow(Guid first, Guid second) =>
		[("1 details", new TitleDetailsData(first)), ("2 details", new TitleDetailsData(second))];

	/// <summary>
	/// Under a reply to something that changed titles, the way to see them now: "Show details" for
	/// one, numbered to match the reply's list for several.
	/// </summary>
	public Task<InlineKeyboardMarkup> TitleDetailsButtonsAsync(params IReadOnlyList<Guid> titleIds) =>
		RowAsync(titleIds is [var only]
			? [("Show details", new TitleDetailsData(only))]
			: [.. titleIds.Select((id, i) => ($"{i + 1} details", (ReplyData)new TitleDetailsData(id)))]);

	/// <summary>Labels are numbered to match the message's list, since groups can repeat.</summary>
	/// <param name="origin">The details the menu was opened from, which the source picked redraws.</param>
	public Task<InlineKeyboardMarkup> PrimarySourceMenuAsync(List<TitleSourceDto> sources, DetailsOrigin? origin) =>
		ColumnAsync(
			sources.Select((source, i) => (source, i)),
			entry => (
				$"{entry.i + 1}. {entry.source.ReleaserName}{(entry.source.IsPrimary ? " ★" : "")}",
				new SetPrimarySourceData(entry.source.Id, origin)));

	/// <summary>Numbered as the message lists them.</summary>
	/// <param name="origin">The details the menu was opened from, which the reparse redraws.</param>
	public Task<InlineKeyboardMarkup> ReparseMenuAsync(List<TitleSourceDto> sources, DetailsOrigin? origin) =>
		ColumnAsync(
			sources.Select((source, i) => (source, i)),
			entry => ($"{entry.i + 1}. {entry.source.ReleaserName}", new ReparseSourceData(entry.source.Id, origin)));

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
