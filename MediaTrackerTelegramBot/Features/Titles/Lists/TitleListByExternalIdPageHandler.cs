using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

public sealed class TitleListByExternalIdPageHandler(TitleListPresenter presenter)
	: CallbackHandler<TitleListByExternalIdPageData>
{
	protected override async Task HandleAsync(
		TitleListByExternalIdPageData data, CallbackContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(query: null, status: null, data.Page, data.State);

		await list.EditAsync(context.Bot, context.ChatId, context.MessageId, ct);
	}
}
