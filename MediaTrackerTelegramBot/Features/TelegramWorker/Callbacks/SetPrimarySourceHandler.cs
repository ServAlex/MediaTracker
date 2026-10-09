using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class SetPrimarySourceHandler(ICoreApi api, ReplyMarkupFactory markup) : CallbackHandler<SetPrimarySourceData>
{
	protected override async Task HandleAsync(SetPrimarySourceData data, CallbackContext context, CancellationToken ct)
	{
		// Read before writing: the previous primary is whichever it is at the moment of the press.
		var source = await api.GetSource(data.SourceId);
		var title = await api.GetTitle(source.TitleId);
		var previous = (await api.GetSourcesForTitle(source.TitleId)).FirstOrDefault(s => s.IsPrimary);

		var chosen = Escape(SourceName.Of(source));
		string outcome;
		if (source.IsPrimary)
		{
			outcome = $"<b>{chosen}</b> is already the primary source";
		}
		else
		{
			await api.PromoteSource(source.Id);
			outcome = $"primary source: {Escape(previous is null ? "none" : SourceName.Of(previous))} -> <b>{chosen}</b>";
		}

		// Like the status menu, it becomes the record of the choice: no source buttons left to press,
		// only the way to the title.
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			$"<b>{Escape(title.Shown())}</b>\n{outcome}",
			parseMode: ParseMode.Html,
			replyMarkup: await markup.TitleDetailsButtonsAsync(title.Id),
			cancellationToken: ct);
	}
}
