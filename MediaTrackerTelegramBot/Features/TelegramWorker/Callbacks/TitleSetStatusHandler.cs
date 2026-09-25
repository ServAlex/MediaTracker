using MediaTrackerContracts;
using MediaTrackerContracts.Titles;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleSetStatusHandler(ICoreApi api, TitleMessageSender titleMessages)
	: CallbackHandler<TitleSetStatusData>
{
	protected override async Task HandleAsync(TitleSetStatusData data, CallbackContext context, CancellationToken ct)
	{
		await api.SetTitleStatus(data.Id, new SetTitleStatusDto(data.S));

		var title = await api.GetTitle(data.Id);
		await titleMessages.SendAsync(context.Bot, context.ChatId, title, ct);
	}
}
