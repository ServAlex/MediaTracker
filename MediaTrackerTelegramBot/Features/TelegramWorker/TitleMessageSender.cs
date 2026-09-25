using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>One title, as the bot shows it in a list or after a change.</summary>
public sealed class TitleMessageSender(ReplyMarkupFactory markup)
{
	public async Task SendAsync(ITelegramBotClient botClient, long chatId, TitleDto title, CancellationToken ct)
	{
		var text = $"{title.Name} ({title.Status})\n{title.MainSourceName}\n{title.MainSourceLink}";

		await botClient.SendMessage(
			chatId,
			text,
			replyMarkup: await markup.TitleAsync(title),
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			cancellationToken: ct);
	}
}
