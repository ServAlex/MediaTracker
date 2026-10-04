using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class ListPendingIdHandler(TitleListPresenter presenter) : CommandHandler("/listPendingId", "List titles whose AniList id awaits approval")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(
			query: null, status: null, page: 0, externalIdState: ResolutionState.Provisional);

		await context.Bot.SendMessage(
			context.ChatId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
	}
}
