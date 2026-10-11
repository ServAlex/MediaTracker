using MediaTrackerContracts;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>
/// Title details for one position of a title list: headed by what the list is, with a row to step
/// to the titles around it. The list is read again on every step, so it is what is there now.
/// </summary>
public sealed class TitleDetailsInList(ICoreApi api, ReplyMarkupFactory markup, TitleListPresenter lists)
{
	public async Task<TitleListMessage> RenderAsync(int at, TitleListFilter filter)
	{
		var titles = await lists.LoadAsync(filter);
		if (titles.Count == 0) return new("No titles found", null);

		// The list may have shrunk since the button was drawn.
		at = Math.Clamp(at, 0, titles.Count - 1);

		var steps = Pager.Row(at, titles.Count, position => new TitleDetailsPageData(position, filter));
		var (_, text, menu, preview) = await TitleDetailsView.LoadAsync(api, markup, titles[at].Id, steps);

		return new($"{TitleListPresenter.Heading(filter)}\n\n{text}", menu, preview);
	}
}
