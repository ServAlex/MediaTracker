using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

public sealed class ListPendingIdHandler(TitleListPresenter presenter) : CommandHandler("/listPendingId", "List titles whose AniList id awaits approval")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(
			query: null, status: null, page: 0, externalIdState: ResolutionState.Provisional);

		await list.SendAsync(context.Bot, context.ChatId, ct);
	}
}
