using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot.Types.ReplyMarkups;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// One page of titles as a single message: a numbered list, a row of buttons carrying those
/// numbers, and a row to move between pages.
/// </summary>
public sealed class TitleListPresenter(ICoreApi api, ReplyMarkupFactory markup)
{
	public const int PageSize = 5;

	// Telegram shows at most 8 buttons in a row.
	private const int ButtonsPerRow = 5;

	// Telegram rejects an empty button label and trims a space, so a disabled slot holds a
	// braille blank to keep the row's positions.
	private const string Blank = "⠀";

	public async Task<(string Text, InlineKeyboardMarkup? Markup)> RenderAsync(
		string? query,
		TitleStatus? status,
		int page)
	{
		// The inline codec cannot tell an absent string from an empty one, and Core reads
		// null as "no filter".
		query = string.IsNullOrWhiteSpace(query) ? null : query;

		var titles = await api.GetTitles(query, status);
		if (titles.Count == 0) return ("No titles found", null);

		var pageCount = (titles.Count + PageSize - 1) / PageSize;
		page = Math.Clamp(page, 0, pageCount - 1);

		var onPage = titles.Skip(page * PageSize).Take(PageSize).ToList();
		var firstNumber = page * PageSize + 1;

		// Filtering by status makes every line's status the same, so it moves to a heading.
		var heading = status is null ? [] : new[] { $"List by <b>{status}</b>:", "" };
		var lines = onPage.Select((title, index) =>
			status is null
				? $"{firstNumber + index}. <b>{Escape(title.Name)}</b> (<b>{title.Status}</b>)"
				: $"{firstNumber + index}. <b>{Escape(title.Name)}</b>");

		List<(string Text, ReplyData Data)> numbers =
		[
			.. onPage.Select((title, index) => ($"{firstNumber + index}", (ReplyData)new TitleCardData(title.Id))),
			// a short last page keeps the grid, so the rows below it do not move
			.. Enumerable.Repeat(Empty, PageSize - onPage.Count)
		];

		List<List<(string Text, ReplyData Data)>> rows =
		[
			.. numbers.Chunk(ButtonsPerRow).Select(row => row.ToList()),
			Navigation(query, status, page, pageCount)
		];

		return (string.Join("\n", heading.Concat(lines)), await markup.KeyboardAsync(rows));
	}

	private static List<(string Text, ReplyData Data)> Navigation(
		string? query,
		TitleStatus? status,
		int page,
		int pageCount)
	{
		var back = page > 0;
		var forward = page < pageCount - 1;

		return
		[
			Step("|<", back, new TitleListPageData(0, query, status)),
			Step("<", back, new TitleListPageData(page - 1, query, status)),
			($"{page + 1}/{pageCount}", new NoopData()),
			Step(">", forward, new TitleListPageData(page + 1, query, status)),
			Step(">|", forward, new TitleListPageData(pageCount - 1, query, status))
		];
	}

	private static (string Text, ReplyData Data) Step(string label, bool available, ReplyData target) =>
		available ? (label, target) : Empty;

	private static (string Text, ReplyData Data) Empty => (Blank, new NoopData());
}
