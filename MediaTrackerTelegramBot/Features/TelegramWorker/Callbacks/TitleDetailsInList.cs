using MediaTrackerContracts;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>
/// Title details for one position of a title list: headed by what the list is, with a row to step
/// to the titles around it. The list is read again on every step, so it is what is there now.
/// </summary>
public sealed class TitleDetailsInList(ICoreApi api, ReplyMarkupFactory markup, TitleListPresenter lists)
{
	/// <param name="note">An HTML line under the heading saying what was just done.</param>
	public async Task<TitleListMessage> RenderAsync(ListPosition position, string? note = null)
	{
		var filter = position.Filter;
		var titles = await lists.LoadAsync(filter);
		var heading = TitleListPresenter.Heading(filter);
		var notes = note is null ? "" : $"{note}\n\n";
		if (titles.Count == 0) return new($"{heading}\n\n{notes}No titles left in this list.", null);

		// The list may have shrunk since the button was drawn, and after acting on a title that
		// leaves the list, the same position is the next one: approving steps through the rest.
		var at = Math.Clamp(position.At, 0, titles.Count - 1);
		var here = new ListPosition(at, filter);

		var steps = Pager.Row(at, titles.Count, target => new TitleDetailsPageData(new ListPosition(target, filter)));
		var (_, text, menu, preview) = await TitleDetailsView.LoadAsync(api, markup, titles[at].Id, here, steps);

		return new($"{heading}\n\n{notes}{text}", menu, preview);
	}

	/// <summary>
	/// A title's details after its external id changed: where it was in the list it was opened from,
	/// else on their own. A change that merged it away shows the survivor, on its own, since the
	/// list position no longer leads to it.
	/// </summary>
	/// <param name="note">An HTML line saying what was done; replaced by the merge note when it merged.</param>
	public async Task<TitleListMessage> AfterIdChangeAsync(Guid titleId, Guid? mergedInto, ListPosition? from, string? note)
	{
		if (mergedInto is null && from is not null) return await RenderAsync(from, note);

		note = mergedInto is null ? note : TitleDetailsView.MergedNote;
		var (_, text, menu, preview) = await TitleDetailsView.LoadAsync(api, markup, mergedInto ?? titleId);
		return new(note is null ? text : $"{note}\n\n{text}", menu, preview);
	}
}
