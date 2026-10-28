using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Features.Titles.Lists;
using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Titles.Details;

/// <summary>A title's details message as it is right now: text and menu.</summary>
public sealed class TitleDetailsView(ICoreApi api, Keyboards keyboards)
{
	/// <summary>Heads the survivor's details when an id the user approved or set merged two titles.</summary>
	public const string MergedNote = "<i>Merged into this title, which already had the same id approved.</i>";

	/// <summary>A title's details on their own, under a note when there is one.</summary>
	/// <param name="note">HTML, above the details.</param>
	public async Task<TitleListMessage> MessageAsync(Guid titleId, string? note = null)
	{
		var (_, text, menu, preview) = await LoadAsync(titleId);
		return new(note is null ? text : $"{note}\n\n{text}", menu, preview);
	}

	/// <param name="from">See <see cref="TitleDetailsMenu.Rows"/>.</param>
	/// <param name="footer">See <see cref="TitleDetailsMenu.Rows"/>.</param>
	public async Task<(TitleDto Title, string Text, InlineKeyboardMarkup Markup, LinkPreviewOptions Preview)> LoadAsync(
		Guid titleId, ListPosition? from = null, List<(string Text, ReplyData Data)>? footer = null)
	{
		var title = await api.GetTitle(titleId);
		var sources = await api.GetSourcesForTitle(titleId);
		var candidates = await api.GetDuplicates(titleId: titleId);
		var verdicts = await api.GetVerdicts(titleId);
		var merges = await api.GetMerges(titleId);

		return (
			title,
			TitleDetailsText.Render(title, sources),
			await keyboards.KeyboardAsync(TitleDetailsMenu.Rows(title, sources, candidates.Count, verdicts.Count, merges.Count, from, footer)),
			TitleDetailsText.Preview);
	}
}
