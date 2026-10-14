using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Titles.Status;

/// <summary>The card's "Set status": the status picked answers with the record alone.</summary>
public sealed class TitleSetStatusShowMenuHandler(ICoreApi api, ReplyMarkupFactory markup)
	: CallbackHandler<TitleSetStatusShowMenuData>
{
	protected override async Task HandleAsync(
		TitleSetStatusShowMenuData data, CallbackContext context, CancellationToken ct) =>
		await StatusMenu.SendAsync(api, markup, data.Id, null, context, ct);
}

/// <summary>Title details' "Set status": the status picked redraws them.</summary>
public sealed class DetailsSetStatusMenuHandler(ICoreApi api, ReplyMarkupFactory markup)
	: CallbackHandler<DetailsSetStatusMenuData>
{
	protected override async Task HandleAsync(
		DetailsSetStatusMenuData data, CallbackContext context, CancellationToken ct) =>
		await StatusMenu.SendAsync(api, markup, data.Id, new DetailsOrigin(context.MessageId, data.In), context, ct);
}

internal static class StatusMenu
{
	public static async Task SendAsync(
		ICoreApi api, ReplyMarkupFactory markup, Guid titleId, DetailsOrigin? origin, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(titleId);

		await context.Bot.SendMessage(
			context.ChatId,
			$"Set status for\n<b>{Escape(title.DisplayName)}</b>",
			parseMode: ParseMode.Html,
			replyMarkup: await markup.SetStatusMenuAsync(titleId, origin),
			cancellationToken: ct);
	}
}
