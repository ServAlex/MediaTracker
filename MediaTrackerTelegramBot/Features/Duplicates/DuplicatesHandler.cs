using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.Duplicates;

/// <summary>Starts reviewing duplicate candidates, all of them or those matching the text after the command.</summary>
public sealed class DuplicatesHandler(DuplicateReviewPresenter presenter) : CommandHandler("/duplicates", "Review possible duplicate titles", "[name]")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var query = Arguments(context.Message);
		var scope = new ReviewScope(null, query.Length == 0 ? null : query);

		var (text, keyboard) = await presenter.RenderAsync(0, scope);

		await context.Bot.SendMessage(
			context.ChatId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: keyboard,
			cancellationToken: ct);
	}
}
