namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>What /listPendingId and /listNoId send, from a button.</summary>
public sealed class ExternalIdListHandler(TitleListPresenter presenter) : CallbackHandler<ExternalIdListData>
{
	protected override async Task HandleAsync(ExternalIdListData data, CallbackContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(query: null, status: null, page: 0, externalIdState: data.State);

		await list.SendAsync(context.Bot, context.ChatId, ct);
	}
}
