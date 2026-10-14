using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types;
using MediaTrackerTelegramBot.Features.Titles.Lists;
using MediaTrackerTelegramBot.Messaging.Buttons;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Titles;

/// <summary>One title, as the bot shows it in a list or after a change.</summary>
public sealed class TitleMessageSender(ReplyMarkupFactory markup)
{
	/// <param name="note">An HTML line above the card, saying why it is shown.</param>
	public async Task SendAsync(ITelegramBotClient botClient, long chatId, TitleDto title, CancellationToken ct, string? note = null) =>
		await new TitleListMessage(
			(note is null ? "" : $"{note}\n\n") +
			$"<b>{Escape(title.DisplayName)}</b> (<b>{title.Status}</b>)\n" +
			$"{Escape(title.MainSourceName)}\n" +
			$"{Escape(title.MainSourceLink)}",
			await markup.TitleAsync(title),
			new LinkPreviewOptions { IsDisabled = true }).SendAsync(botClient, chatId, ct);
}
