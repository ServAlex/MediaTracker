using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Messaging;
using MediaTrackerTelegramBot.Messaging.Buttons;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

/// <summary>
/// One page of titles as a single message: a numbered list, a row of buttons carrying those
/// numbers, and a row to move between pages. A list of one is that title's details instead, since
/// the list would only offer a button to them.
/// </summary>
public sealed class TitleListPresenter(ICoreApi api, Keyboards keyboards, TitleDetailsView details)
{
	public const int PageSize = 5;

	// Telegram shows at most 8 buttons in a row.
	private const int ButtonsPerRow = 5;

	public const string OnlyOneNote = "<i>The only title found.</i>";

	public async Task<TitleListMessage> RenderAsync(
		string? query,
		TitleStatus? status,
		int page,
		ResolutionState? externalIdState = null,
		bool severalSources = false)
	{
		// The inline codec cannot tell an absent string from an empty one, and Core reads
		// null as "no filter".
		var filter = TitleListFilter.Of(query, status, externalIdState, severalSources);
		query = filter.Query;

		var titles = await LoadAsync(filter);
		if (titles.Count == 0) return new("No titles found", null);
		if (titles is [var only]) return await details.MessageAsync(only.Id, OnlyOneNote);

		var pageCount = (titles.Count + PageSize - 1) / PageSize;
		page = Math.Clamp(page, 0, pageCount - 1);

		var onPage = titles.Skip(page * PageSize).Take(PageSize).ToList();
		var firstNumber = page * PageSize + 1;

		// Filtering by status makes every line's status the same, so it moves to a heading.
		var heading = FilterHeading(filter) is { } line ? new[] { line, "" } : [];
		var lines = onPage.Select((title, index) =>
			$"{firstNumber + index}. <b>{Escape(title.DisplayName)}</b>" +
			(status is null ? $" (<b>{title.Status}</b>)" : "") +
			(severalSources ? $" — {title.SourceCount} sources" : ""));

		List<(string Text, ReplyData Data)> numbers =
		[
			.. onPage.Select((_, index) => ($"{firstNumber + index}", (ReplyData)new TitleDetailsFromListData(new ListPosition(firstNumber - 1 + index, filter)))),
			// a short last page keeps the grid, so the rows below it do not move
			.. Enumerable.Repeat(Pager.Empty, PageSize - onPage.Count)
		];

		List<List<(string Text, ReplyData Data)>> rows =
		[
			.. numbers.Chunk(ButtonsPerRow).Select(row => row.ToList()),
			Pager.Row(page, pageCount, target => (externalIdState, severalSources) switch
			{
				({ } state, _) => new TitleListByExternalIdPageData(target, state),
				(_, true) => new TitleListSeveralSourcesPageData(target),
				_ => new TitleListPageData(target, query, status)
			})
		];

		return new(string.Join("\n", heading.Concat(lines)), await keyboards.KeyboardAsync(rows));
	}

	/// <summary>The list's titles in the order it numbers them; details step through the same order.</summary>
	public async Task<List<TitleDto>> LoadAsync(TitleListFilter filter)
	{
		var titles = await api.GetTitles(filter.Query, filter.Status, filter.State, filter.SeveralSources ? 2 : null);

		// Titles with several sources are reviewed for wrong joins, so the newest join comes first.
		return filter.SeveralSources
			? titles.OrderByDescending(t => t.LastSourceAddedAt).ThenBy(t => t.DisplayName, Alphabetical.Comparer).ToList()
			: titles.OrderBy(t => t.DisplayName, Alphabetical.Comparer).ToList();
	}

	/// <summary>What a list is, for title details opened from it: its heading, or the search or "all" it lacks.</summary>
	public static string Heading(TitleListFilter filter) =>
		FilterHeading(filter) ?? (filter.Query is { } query ? $"Search “{Escape(query)}”:" : "All titles:");

	private static string? FilterHeading(TitleListFilter filter) => filter switch
	{
		{ SeveralSources: true } => "Titles with several sources, newest join first:",
		{ Status: { } s } => $"List by <b>{s}</b>:",
		{ State: ResolutionState.Provisional } => "AniList id waiting for approval:",
		{ State: ResolutionState.NoMatch } => "No AniList id found:",
		{ State: { } state } => $"AniList id <b>{state}</b>:",
		_ => null
	};
}
