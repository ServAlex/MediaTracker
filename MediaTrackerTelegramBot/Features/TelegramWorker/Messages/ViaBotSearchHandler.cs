using MediaTrackerTelegramBot.Features.TelegramWorker.Inline;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>
/// Searches for what was picked from the bot's suggestions, or typed after "@bot" and sent as is.
/// A reply to a prompt is the prompt's, so this sits after them.
/// </summary>
public sealed class ViaBotSearchHandler(TitleListPresenter presenter, BotIdentity identity) : IMessageHandler
{
	public int Order => 2;

	// Whose bot or mention it is needs Telegram, so that is settled in HandleAsync.
	public bool Matches(Message message) =>
		message.Text is { } text && (message.ViaBot is not null || text.StartsWith('@'));

	public async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var me = await identity.GetAsync(context.Bot, ct);
		var text = context.Message.Text!;
		var mention = $"@{me.Username}";

		string query;
		if (context.Message.ViaBot?.Id == me.Id)
			query = text.Trim();
		else if (text.StartsWith(mention, StringComparison.OrdinalIgnoreCase))
			query = text[mention.Length..].Trim();
		else
			return;

		if (query.Length == 0)
		{
			await context.Bot.SendMessage(context.ChatId, "Type a name or #tag after the bot's name",
				replyMarkup: SearchButton.Keyboard, cancellationToken: ct);
			return;
		}

		var (list, keyboard) = await presenter.RenderAsync(query, status: null, page: 0);

		await context.Bot.SendMessage(context.ChatId, list, parseMode: ParseMode.Html, replyMarkup: keyboard, cancellationToken: ct);
	}
}
