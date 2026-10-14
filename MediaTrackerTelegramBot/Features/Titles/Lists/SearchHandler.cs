using Telegram.Bot;
using MediaTrackerTelegramBot.Features.Inline;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

public sealed class SearchHandler(TitleListPresenter presenter) : CommandHandler("/search", "Search titles by name", "name")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var query = Arguments(context.Message);

		if (query.Length == 0)
		{
			await context.Bot.SendMessage(context.ChatId, "Tap Search and type a name or #tag",
				replyMarkup: SearchButton.Keyboard, cancellationToken: ct);
			return;
		}

		// too short to be worth a round trip
		if (query.Length < 3)
		{
			await context.Bot.SendMessage(context.ChatId, "Search needs at least 3 characters", cancellationToken: ct);
			return;
		}

		var list = await presenter.RenderAsync(query, status: null, page: 0);

		await list.SendAsync(context.Bot, context.ChatId, ct);
	}
}
