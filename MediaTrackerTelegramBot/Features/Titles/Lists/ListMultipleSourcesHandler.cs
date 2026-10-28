using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

/// <summary>Titles joined from several posts, to check that each join was right.</summary>
public sealed class ListMultipleSourcesHandler(TitleListPresenter presenter)
	: CommandHandler("/listMultipleSources", "List titles with several sources, to check joins")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var list = await presenter.RenderAsync(query: null, status: null, page: 0, severalSources: true);

		await list.SendAsync(context.Bot, context.ChatId, ct);
	}
}
