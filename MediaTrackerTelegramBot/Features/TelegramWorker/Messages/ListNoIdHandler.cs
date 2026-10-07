using MediaTrackerContracts.Titles;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class ListNoIdHandler(TitleListPresenter presenter) : CommandHandler("/listNoId", "List titles with no AniList id found")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(
			query: null, status: null, page: 0, externalIdState: ResolutionState.NoMatch);

		await list.SendAsync(context.Bot, context.ChatId, ct);
	}
}
