using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

public sealed class ListAllHandler(TitleListPresenter presenter) : CommandHandler("/listAll", "List all titles")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(query: null, status: null, page: 0);

		await list.SendAsync(context.Bot, context.ChatId, ct);
	}
}
