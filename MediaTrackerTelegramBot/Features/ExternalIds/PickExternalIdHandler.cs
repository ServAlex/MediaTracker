using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.ExternalIds;

/// <summary>Sets and approves the entry picked, and turns the prompt into the record of the pick.</summary>
public sealed class PickExternalIdHandler(ICoreApi api, Keyboards keyboards, TitleDetailsInList details)
	: CallbackHandler<PickExternalIdData>
{
	protected override async Task HandleAsync(PickExternalIdData data, CallbackContext context, CancellationToken ct)
	{
		TitleDto title;
		ApproveExternalIdsResultDto result;
		try
		{
			title = await api.GetTitle(data.Id);
			result = await api.SetExternalId(data.Id,
				new SetExternalIdDto(ExternalIdSource.AniList, data.AniListId, $"telegram:{context.SenderId}"));
		}
		catch (ApiException e) when (e.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.NotFound)
		{
			await RecordAsync(context, Refusal(e.StatusCode, data.AniListId), null, ct);
			return;
		}

		var set = $"AniList id set: {ExternalIdLinks.AniList(data.AniListId)}";
		var record = $"<b>{Escape(title.DisplayName)}</b>\n{set}";
		var current = result.MergedInto ?? data.Id;
		var redrawn = data.Origin is { } origin
			&& await details.TryRedrawAsync(context.Bot, context.ChatId, origin, data.Id,
				new ChangeNote($"<i>{Escape(title.DisplayName)}\n{set}</i>", "<i>AniList id set.</i>"), ct, result.MergedInto);

		await RecordAsync(context, record, redrawn ? null : await keyboards.RowAsync(TitleDetailsButtons.Row(current)), ct);
	}

	private static Task RecordAsync(
		CallbackContext context, string text, InlineKeyboardMarkup? buttons, CancellationToken ct) =>
		context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			text,
			parseMode: ParseMode.Html,
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			replyMarkup: buttons,
			cancellationToken: ct);

	private static string Refusal(HttpStatusCode status, int aniListId) => status switch
	{
		HttpStatusCode.BadRequest => $"AniList has no entry {aniListId}",
		HttpStatusCode.Conflict => "This title's AniList id is already approved",
		_ => "This title no longer exists"
	};
}
