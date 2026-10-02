using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>A title's details message as it is right now: text and menu.</summary>
public static class TitleDetailsView
{
	public static async Task<(TitleDto Title, string Text, InlineKeyboardMarkup Markup)> LoadAsync(
		ICoreApi api, ReplyMarkupFactory markup, Guid titleId)
	{
		var title = await api.GetTitle(titleId);
		var sources = await api.GetSourcesForTitle(titleId);
		var candidates = await api.GetDuplicates(titleId: titleId);
		var verdicts = await api.GetVerdicts(titleId);

		return (
			title,
			TitleDetailsText.Render(title, sources),
			await markup.TitleDetailsMenuAsync(title, sources, candidates.Count, verdicts.Count));
	}
}
