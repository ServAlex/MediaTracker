using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Sources;

public sealed class SetPrimarySourceHandler(ICoreApi api, Keyboards keyboards, TitleDetailsInList details)
	: CallbackHandler<SetPrimarySourceData>
{
	protected override async Task HandleAsync(SetPrimarySourceData data, CallbackContext context, CancellationToken ct)
	{
		// Read before writing: the previous primary is whichever it is at the moment of the press.
		var source = await api.GetSource(data.SourceId);
		var title = await api.GetTitle(source.TitleId);
		var previous = (await api.GetSourcesForTitle(source.TitleId)).FirstOrDefault(s => s.IsPrimary);

		var chosen = Unlinked(source.ReleaserName);
		string outcome;
		if (source.IsPrimary)
		{
			outcome = $"<b>{chosen}</b> is already the primary source";
		}
		else
		{
			await api.PromoteSource(source.Id);
			outcome = $"primary source: {Unlinked(previous is null ? "none" : previous.ReleaserName)} -> <b>{chosen}</b>";
		}

		var record = $"<b>{Escape(title.DisplayName)}</b>\n{outcome}";
		var redrawn = data.Origin is { } origin
			&& await details.TryRedrawAsync(
				context.Bot, context.ChatId, origin, title.Id, new ChangeNote($"<i>{Escape(title.DisplayName)}\n{outcome}</i>", $"<i>{outcome}</i>"), ct);

		// Like the status menu, it becomes the record of the choice: no source buttons left to press,
		// and the way to the title unless the details it was opened from show it already.
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			record,
			parseMode: ParseMode.Html,
			replyMarkup: redrawn ? null : await keyboards.RowAsync(TitleDetailsButtons.Row(title.Id)),
			cancellationToken: ct);
	}
}
