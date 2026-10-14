using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
namespace MediaTrackerTelegramBot.Features.Titles.Details;

public sealed class TitleDetailsPageHandler(TitleDetailsInList details) : CallbackHandler<TitleDetailsPageData>
{
	protected override async Task HandleAsync(TitleDetailsPageData data, CallbackContext context, CancellationToken ct) =>
		await (await details.RenderAsync(data.In)).EditAsync(context.Bot, context.ChatId, context.MessageId, ct);
}
