using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.TitleSources;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Sources;

/// <summary>Splits the source off, redraws the title it left, and offers the way to the new one.</summary>
public sealed class SplitSourceHandler(ICoreApi api, Keyboards keyboards, TitleDetailsInList details)
	: CallbackHandler<SplitSourceData>
{
	protected override async Task HandleAsync(SplitSourceData data, CallbackContext context, CancellationToken ct)
	{
		var source = await api.GetSource(data.SourceId);
		var title = await api.GetTitle(source.TitleId);
		var releaser = Unlinked(source.ReleaserName);

		Guid? splitId = null;
		string outcome;
		try
		{
			var split = await api.SplitSource(source.Id, new SplitSourceDto($"telegram:{context.SenderId}"));
			splitId = split.Id;
			outcome = $"split off <b>{releaser}</b> into a new title, <b>{Escape(split.DisplayName)}</b>";
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.Conflict)
		{
			outcome = $"<b>{releaser}</b> is the main source now, so it was not split off";
		}

		var record = $"<b>{Escape(title.DisplayName)}</b>\n{outcome}";
		var redrawn = splitId is not null
			&& data.Origin is { } origin
			&& await details.TryRedrawAsync(
				context.Bot, context.ChatId, origin, title.Id, new ChangeNote($"<i>{Escape(title.DisplayName)}\n{outcome}</i>", $"<i>{outcome}</i>"), ct);

		// The record of the choice, with the way to the new title; the one it left is redrawn above
		// when it can be, and otherwise reached from here too.
		List<Guid> shown = splitId is { } id ? redrawn ? [id] : [title.Id, id] : [title.Id];
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			record,
			parseMode: ParseMode.Html,
			replyMarkup: await keyboards.RowAsync(TitleDetailsButtons.Row(shown)),
			cancellationToken: ct);
	}
}
