using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>One title, as the bot shows it in a list or after a change.</summary>
public sealed class TitleMessageSender(ReplyMarkupFactory markup)
{
	public async Task SendAsync(ITelegramBotClient botClient, long chatId, TitleDto title, CancellationToken ct)
	{
		var text =
			$"<b>{Escape(title.Shown())}</b> (<b>{title.Status}</b>)\n" +
			$"{Escape(title.MainSourceName)}\n" +
			$"{Escape(title.MainSourceLink)}";

		await botClient.SendMessage(
			chatId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: await markup.TitleAsync(title),
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			cancellationToken: ct);
	}
}
