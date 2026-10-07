using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>A page of titles, or the one title a list came to, sent new or over the page it replaces.</summary>
public sealed record TitleListMessage(string Text, InlineKeyboardMarkup? Markup, LinkPreviewOptions? Preview = null)
{
	public Task SendAsync(ITelegramBotClient bot, long chatId, CancellationToken ct) =>
		bot.SendMessage(chatId, Text, parseMode: ParseMode.Html, linkPreviewOptions: Preview, replyMarkup: Markup, cancellationToken: ct);

	public Task EditAsync(ITelegramBotClient bot, long chatId, int messageId, CancellationToken ct) =>
		bot.EditMessageText(chatId, messageId, Text, parseMode: ParseMode.Html, linkPreviewOptions: Preview, replyMarkup: Markup, cancellationToken: ct);
}
