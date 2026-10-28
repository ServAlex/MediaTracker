using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Duplicates.UndoMerge;

/// <summary>The titles merged into this one that can still be taken back out, newest first.</summary>
public sealed class UndoMergeMenuHandler(ICoreApi api, Keyboards keyboards) : CallbackHandler<UndoMergeMenuData>
{
	protected override async Task HandleAsync(UndoMergeMenuData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var merges = await api.GetMerges(data.Id);

		var text = new StringBuilder();
		text.AppendLine("Take a merged title back out of");
		text.AppendLine($"<b>{Escape(title.DisplayName)}</b>");
		text.AppendLine("with its sources:");
		text.AppendLine();
		foreach (var (merge, i) in merges.Select((m, i) => (m, i)))
			text.AppendLine($"{i + 1}. <b>{Escape(merge.LoserName)}</b>, merged {merge.MergedAt:yyyy-MM-dd}, {Sources(merge.SourceCount)}");

		await context.Bot.SendMessage(
			context.ChatId,
			text.ToString(),
			parseMode: ParseMode.Html,
			replyMarkup: await keyboards.ColumnAsync(
				merges.Select((merge, i) => (
					$"{i + 1}. {merge.LoserName}",
					(ReplyData)new UndoMergeData(merge.Id, title.Id, data.Origin)))),
			cancellationToken: ct);
	}

	private static string Sources(int count) => count == 1 ? "1 source" : $"{count} sources";
}
