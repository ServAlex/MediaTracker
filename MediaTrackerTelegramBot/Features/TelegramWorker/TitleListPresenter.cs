using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// One page of titles as a single message: a numbered list, a row of buttons carrying those
/// numbers, and a row to move between pages. A list of one is that title's card instead, since
/// the list would only offer a button to it.
/// </summary>
public sealed class TitleListPresenter(ICoreApi api, ReplyMarkupFactory markup, TitleMessageSender cards)
{
	public const int PageSize = 5;

	// Telegram shows at most 8 buttons in a row.
	private const int ButtonsPerRow = 5;

	public const string OnlyOneNote = "<i>The only title found.</i>";

	public async Task<TitleListMessage> RenderAsync(
		string? query,
		TitleStatus? status,
		int page,
		ResolutionState? externalIdState = null)
	{
		// The inline codec cannot tell an absent string from an empty one, and Core reads
		// null as "no filter".
		query = string.IsNullOrWhiteSpace(query) ? null : query;

		var titles = (await api.GetTitles(query, status, externalIdState)).OrderBy(t => t.Shown(), Alphabetical.Comparer).ToList();
		if (titles.Count == 0) return new("No titles found", null);
		if (titles is [var only]) return await cards.RenderAsync(only, OnlyOneNote);

		var pageCount = (titles.Count + PageSize - 1) / PageSize;
		page = Math.Clamp(page, 0, pageCount - 1);

		var onPage = titles.Skip(page * PageSize).Take(PageSize).ToList();
		var firstNumber = page * PageSize + 1;

		// Filtering by status makes every line's status the same, so it moves to a heading.
		var heading = (status, externalIdState) switch
		{
			({ } s, _) => new[] { $"List by <b>{s}</b>:", "" },
			(_, ResolutionState.Provisional) => ["AniList id waiting for approval:", ""],
			(_, ResolutionState.NoMatch) => ["No AniList id found:", ""],
			(_, { } state) => [$"AniList id <b>{state}</b>:", ""],
			_ => []
		};
		var lines = onPage.Select((title, index) =>
			status is null
				? $"{firstNumber + index}. <b>{Escape(title.Shown())}</b> (<b>{title.Status}</b>)"
				: $"{firstNumber + index}. <b>{Escape(title.Shown())}</b>");

		List<(string Text, ReplyData Data)> numbers =
		[
			.. onPage.Select((title, index) => ($"{firstNumber + index}", (ReplyData)new TitleDetailsData(title.Id))),
			// a short last page keeps the grid, so the rows below it do not move
			.. Enumerable.Repeat(Pager.Empty, PageSize - onPage.Count)
		];

		List<List<(string Text, ReplyData Data)>> rows =
		[
			.. numbers.Chunk(ButtonsPerRow).Select(row => row.ToList()),
			Pager.Row(page, pageCount, target => externalIdState is { } state
				? new TitleListByExternalIdPageData(target, state)
				: new TitleListPageData(target, query, status))
		];

		return new(string.Join("\n", heading.Concat(lines)), await markup.KeyboardAsync(rows));
	}
}
