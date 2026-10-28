using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Duplicates.UndoMerge;

/// <summary>Takes the merged title back out, redraws the one it was in, and offers the way to both.</summary>
public sealed class UndoMergeHandler(ICoreApi api, Keyboards keyboards, TitleDetailsInList details)
	: CallbackHandler<UndoMergeData>
{
	protected override async Task HandleAsync(UndoMergeData data, CallbackContext context, CancellationToken ct)
	{
		Guid? restoredId = null;
		string outcome;
		try
		{
			var restored = await api.UndoMerge(data.RecordId, new UndoMergeDto($"telegram:{context.SenderId}"));
			restoredId = restored.Id;
			outcome = $"took <b>{Escape(restored.DisplayName)}</b> back out, with its sources";
		}
		catch (ApiException e) when (e.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound)
		{
			outcome = "the merge could not be undone: it was undone already, or its sources have left";
		}

		var title = await api.GetTitle(data.TitleId);
		var redrawn = restoredId is not null
			&& data.Origin is { } origin
			&& await details.TryRedrawAsync(
				context.Bot, context.ChatId, origin, title.Id, new ChangeNote($"<i>{Escape(title.DisplayName)}\n{outcome}</i>", $"<i>{outcome}</i>"), ct);

		List<Guid> shown = restoredId is { } id ? redrawn ? [id] : [title.Id, id] : [title.Id];
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			$"<b>{Escape(title.DisplayName)}</b>\n{outcome}",
			parseMode: ParseMode.Html,
			replyMarkup: await keyboards.RowAsync(TitleDetailsButtons.Row(shown)),
			cancellationToken: ct);
	}
}
