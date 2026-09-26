using MediaTrackerContracts;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleCardHandler(ICoreApi api, TitleMessageSender titleMessages)
	: CallbackHandler<TitleCardData>
{
	protected override async Task HandleAsync(TitleCardData data, CallbackContext context, CancellationToken ct) =>
		await titleMessages.SendAsync(context.Bot, context.ChatId, await api.GetTitle(data.Id), ct);
}
