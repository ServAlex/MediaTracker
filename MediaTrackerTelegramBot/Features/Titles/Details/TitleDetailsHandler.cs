using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Titles.Details;

public sealed class TitleDetailsHandler(TitleDetailsView view) : CallbackHandler<TitleDetailsData>
{
	protected override async Task HandleAsync(TitleDetailsData data, CallbackContext context, CancellationToken ct)
	{
		await (await view.MessageAsync(data.Id)).SendAsync(context.Bot, context.ChatId, ct);
	}
}
