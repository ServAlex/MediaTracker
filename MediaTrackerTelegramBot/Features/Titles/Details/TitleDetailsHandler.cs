using MediaTrackerContracts;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Titles.Details;

public sealed class TitleDetailsHandler(ICoreApi api, ReplyMarkupFactory markup) : CallbackHandler<TitleDetailsData>
{
	protected override async Task HandleAsync(TitleDetailsData data, CallbackContext context, CancellationToken ct)
	{
		await (await TitleDetailsView.MessageAsync(api, markup, data.Id)).SendAsync(context.Bot, context.ChatId, ct);
	}
}
