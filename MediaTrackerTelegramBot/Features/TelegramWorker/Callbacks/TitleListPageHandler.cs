using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleListPageHandler(TitleListPresenter presenter) : CallbackHandler<TitleListPageData>
{
	protected override async Task HandleAsync(TitleListPageData data, CallbackContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(data.Query, data.Status, data.Page);

		await list.EditAsync(context.Bot, context.ChatId, context.MessageId, ct);
	}
}
