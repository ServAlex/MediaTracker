using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Features.Titles.Lists;
using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Titles.StatusReview;

/// <summary>
/// Title details one at a time through the titles of a status, with a button for each status in
/// place of the details menu. The list is read again on every step, so it is what is there now.
/// </summary>
public sealed class StatusReviewPresenter(ICoreApi api, Keyboards keyboards, TitleListPresenter lists)
{
	private const int StatusesPerRow = 3;

	/// <param name="note">An HTML line under the heading saying what was just done.</param>
	public async Task<TitleListMessage> RenderAsync(int at, TitleStatus of, string? note = null)
	{
		var titles = await lists.LoadAsync(TitleListFilter.Of(null, of, null));
		var heading = $"Status review of <b>{of}</b>:\n\n{(note is null ? "" : $"{note}\n\n")}";
		if (titles.Count == 0) return new($"{heading}No titles left in this list.", null);

		at = Math.Clamp(at, 0, titles.Count - 1);
		var id = titles[at].Id;
		var title = await api.GetTitle(id);
		var sources = await api.GetSourcesForTitle(id);

		List<List<(string Text, ReplyData Data)>> rows =
		[
			.. Enum.GetValues<TitleStatus>()
				.Select(status => (Enum.GetName(status) ?? "noname", (ReplyData)new StatusReviewSetData(id, status, at, of)))
				.Chunk(StatusesPerRow)
				.Select(row => row.ToList()),
			[("Show details", new TitleDetailsData(id))],
			Pager.Row(at, titles.Count, target => new StatusReviewPageData(target, of))
		];

		return new(heading + TitleDetailsText.Render(title, sources), await keyboards.KeyboardAsync(rows), TitleDetailsText.Preview);
	}
}
