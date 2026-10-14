using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Titles.Tags;

public sealed class RemoveTagMenuHandler(ICoreApi api, RemoveTagMenu menu) : CallbackHandler<RemoveTagMenuData>
{
	protected override async Task HandleAsync(RemoveTagMenuData data, CallbackContext context, CancellationToken ct)
	{
		var (text, markup) = await menu.RenderAsync(await api.GetTitle(data.Id), data.Origin);

		await context.Bot.SendMessage(context.ChatId, text, parseMode: ParseMode.Html, replyMarkup: markup, cancellationToken: ct);
	}
}
