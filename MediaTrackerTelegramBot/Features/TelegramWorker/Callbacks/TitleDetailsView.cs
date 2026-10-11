using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>A title's details message as it is right now: text and menu.</summary>
public static class TitleDetailsView
{
	/// <summary>Heads the survivor's details when an id the user approved or set merged two titles.</summary>
	public const string MergedNote = "<i>Merged into this title, which already had the same id approved.</i>";

	/// <param name="from">See <see cref="ReplyMarkupFactory.TitleDetailsMenuAsync"/>.</param>
	/// <param name="footer">See <see cref="ReplyMarkupFactory.TitleDetailsMenuAsync"/>.</param>
	public static async Task<(TitleDto Title, string Text, InlineKeyboardMarkup Markup, LinkPreviewOptions Preview)> LoadAsync(
		ICoreApi api, ReplyMarkupFactory markup, Guid titleId,
		ListPosition? from = null, List<(string Text, ReplyData Data)>? footer = null)
	{
		var title = await api.GetTitle(titleId);
		var sources = await api.GetSourcesForTitle(titleId);
		var candidates = await api.GetDuplicates(titleId: titleId);
		var verdicts = await api.GetVerdicts(titleId);

		return (
			title,
			TitleDetailsText.Render(title, sources),
			await markup.TitleDetailsMenuAsync(title, sources, candidates.Count, verdicts.Count, from, footer),
			TitleDetailsText.Preview);
	}
}
