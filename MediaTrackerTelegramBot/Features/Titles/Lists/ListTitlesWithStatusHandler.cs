using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

public sealed class ListTitlesWithStatusHandler(TitleListPresenter presenter)
	: CallbackHandler<ListTitlesWithStatusData>
{
	protected override async Task HandleAsync(
		ListTitlesWithStatusData data, CallbackContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(query: null, status: data.S, page: 0);

		await list.SendAsync(context.Bot, context.ChatId, ct);
	}
}
