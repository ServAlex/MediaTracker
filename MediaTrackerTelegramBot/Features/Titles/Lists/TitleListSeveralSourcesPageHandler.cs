using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

public sealed class TitleListSeveralSourcesPageHandler(TitleListPresenter presenter)
	: CallbackHandler<TitleListSeveralSourcesPageData>
{
	protected override async Task HandleAsync(
		TitleListSeveralSourcesPageData data, CallbackContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(query: null, status: null, data.Page, severalSources: true);

		await list.EditAsync(context.Bot, context.ChatId, context.MessageId, ct);
	}
}
