using MediaTrackerContracts;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>
/// Title details for one position of a title list: headed by what the list is, with a row to step
/// to the titles around it. The list is read again on every step, so it is what is there now.
/// </summary>
public sealed class TitleDetailsInList(
	ICoreApi api, ReplyMarkupFactory markup, TitleListPresenter lists, ILogger<TitleDetailsInList> logger)
{
	/// <param name="note">An HTML line under the heading saying what was just done.</param>
	public Task<TitleListMessage> RenderAsync(ListPosition position, string? note = null) =>
		RenderAsync(position, new ChangeNote(note));

	private async Task<TitleListMessage> RenderAsync(ListPosition position, ChangeNote change)
	{
		var filter = position.Filter;
		var titles = await lists.LoadAsync(filter);
		var heading = TitleListPresenter.Heading(filter);
		if (titles.Count == 0) return new($"{heading}\n\n{Lines(change.Note)}No titles left in this list.", null);

		// The list may have shrunk since the button was drawn, and after acting on a title that
		// leaves the list, the same position is the next one: approving steps through the rest.
		var at = Math.Clamp(position.At, 0, titles.Count - 1);
		var here = new ListPosition(at, filter);
		var notes = Lines(change.For(titles[at].Id));

		var steps = Pager.Row(at, titles.Count, target => new TitleDetailsPageData(new ListPosition(target, filter)));
		var (_, text, menu, preview) = await TitleDetailsView.LoadAsync(api, markup, titles[at].Id, here, steps);

		return new($"{heading}\n\n{notes}{text}", menu, preview);
	}

	/// <summary>
	/// A title's details after something changed it: where it was in the list it was opened from,
	/// else on their own. In a list a merge changes nothing about that — the merged title has left
	/// it like an approved one, and the note names the survivor. On their own, a merge shows the survivor.
	/// </summary>
	/// <param name="change">What was done, said with or without the title's name.</param>
	public async Task<TitleListMessage> AfterChangeAsync(Guid titleId, ListPosition? from, ChangeNote change, Guid? mergedInto = null)
	{
		if (from is not null)
		{
			if (mergedInto is { } survivor)
			{
				var merged = $"<i>Merged into {Escape((await api.GetTitle(survivor)).DisplayName)}, which already had that id approved.</i>";
				change = new ChangeNote(change.Note is null ? merged : $"{change.Note}\n{merged}");
			}

			return await RenderAsync(from, change with { Title = titleId });
		}

		var note = mergedInto is null ? change.For(titleId) : TitleDetailsView.MergedNote;
		var (_, text, menu, preview) = await TitleDetailsView.LoadAsync(api, markup, mergedInto ?? titleId);
		return new($"{Lines(note)}{text}", menu, preview);
	}

	/// <summary>
	/// Redraws the details something was opened from, after it changed the title. False when that
	/// message is gone, for the caller to say so another way.
	/// </summary>
	public async Task<bool> TryRedrawAsync(
		ITelegramBotClient bot, long chatId, DetailsOrigin origin, Guid titleId, ChangeNote change, CancellationToken ct,
		Guid? mergedInto = null)
	{
		var message = await AfterChangeAsync(titleId, origin.In, change, mergedInto);
		try
		{
			await message.EditAsync(bot, chatId, origin.MessageId, ct);
			return true;
		}
		catch (ApiRequestException e) when (e.Message.Contains("message is not modified"))
		{
			// what it shows already: picking the status a title has
			return true;
		}
		catch (ApiRequestException e)
		{
			logger.LogInformation(e, "could not redraw the details something was opened from");
			return false;
		}
	}

	private static string Lines(string? note) => note is null ? "" : $"{note}\n\n";
}

/// <summary>
/// The note over redrawn details saying what was done. The details name their title, so it can say
/// it without the name — unless the details moved on to another title of the list.
/// </summary>
/// <param name="Note">HTML, naming the title.</param>
/// <param name="WithoutName">HTML, for when the details show that title; <paramref name="Note"/> when null.</param>
/// <param name="Title">The title changed; set by the redraw.</param>
public sealed record ChangeNote(string? Note, string? WithoutName = null, Guid? Title = null)
{
	public string? For(Guid shown) => shown == Title || Title is null ? WithoutName ?? Note : Note;

	public static implicit operator ChangeNote(string? note) => new(note);
}
