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

/// <summary>Takes the merged title back out, redraws the one it was in, and offers the details of both.</summary>
public sealed class UndoMergeHandler(ICoreApi api, Keyboards keyboards, TitleDetailsInList details)
	: CallbackHandler<UndoMergeData>
{
	protected override async Task HandleAsync(UndoMergeData data, CallbackContext context, CancellationToken ct)
	{
		TitleDto? restored = null;
		string outcome;
		try
		{
			restored = await api.UndoMerge(data.RecordId, new UndoMergeDto($"telegram:{context.SenderId}"));
			outcome = $"took <b>{Escape(restored.DisplayName)}</b> back out, with its sources";
		}
		catch (ApiException e) when (e.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound)
		{
			outcome = "the merge could not be undone: it was undone already, or its sources have left";
		}

		var title = await api.GetTitle(data.TitleId);
		if (restored is not null && data.Origin is { } origin)
			await details.TryRedrawAsync(
				context.Bot, context.ChatId, origin, title.Id, new ChangeNote($"<i>{Escape(title.DisplayName)}\n{outcome}</i>", $"<i>{outcome}</i>"), ct);

		// Both, numbered as the buttons are, whether or not the one it was in got redrawn.
		var record = restored is null
			? $"<b>{Escape(title.DisplayName)}</b>\n{outcome}"
			: $"Took a merged title back out, with its sources:\n1. <b>{Escape(title.DisplayName)}</b>, the title it was in\n2. <b>{Escape(restored.DisplayName)}</b>";
		List<Guid> shown = restored is null ? [title.Id] : [title.Id, restored.Id];
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			record,
			parseMode: ParseMode.Html,
			replyMarkup: await keyboards.RowAsync(TitleDetailsButtons.Row(shown)),
			cancellationToken: ct);
	}
}
