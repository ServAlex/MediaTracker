using System.Globalization;
using System.Text;
using MediaTrackerContracts;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Duplicates.Verdicts;

/// <summary>
/// One "not a duplicate" verdict as a message. The only action is undoing it — no merge, so a
/// verdict list cannot merge anything by accident.
/// </summary>
public sealed class VerdictReviewPresenter(ICoreApi api, ReplyMarkupFactory markup)
{
	public async Task<(string Text, InlineKeyboardMarkup? Markup)> RenderAsync(int at, Guid titleId)
	{
		var verdicts = await api.GetVerdicts(titleId);
		if (verdicts.Count == 0) return ("No verdicts left.", null);

		at = Math.Clamp(at, 0, verdicts.Count - 1);
		var verdict = verdicts[at];
		var pair = await TitlePair.LoadAsync(api, verdict.TitleA.Id, verdict.TitleB.Id);

		var text = new StringBuilder();
		text.AppendLine($"<b>Not a duplicate {at + 1} of {verdicts.Count}</b>");
		text.AppendLine(
			$"Decided {verdict.DecidedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} at score {verdict.ScoreAtDecision}");
		text.AppendLine();
		pair.AppendTo(text);

		List<List<(string Text, ReplyData Data)>> rows =
		[
			[("Invalidate verdict", new InvalidateVerdictData(verdict.Id, at, titleId))],
			pair.DetailsRow(),
			Pager.Row(at, verdicts.Count, position => new VerdictPageData(position, titleId))
		];

		return (text.ToString(), await markup.KeyboardAsync(rows));
	}
}
