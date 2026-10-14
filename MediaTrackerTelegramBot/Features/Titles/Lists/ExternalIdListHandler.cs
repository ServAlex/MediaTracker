using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
namespace MediaTrackerTelegramBot.Features.Titles.Lists;

/// <summary>What /listPendingId and /listNoId send, from a button.</summary>
public sealed class ExternalIdListHandler(TitleListPresenter presenter) : CallbackHandler<ExternalIdListData>
{
	protected override async Task HandleAsync(ExternalIdListData data, CallbackContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(query: null, status: null, page: 0, externalIdState: data.State);

		await list.SendAsync(context.Bot, context.ChatId, ct);
	}
}
