using Microsoft.Extensions.Logging;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>Deletes a message that has served its purpose, such as an answered prompt.</summary>
public static class MessageCleanup
{
	public static async Task TryDeleteAsync(ITelegramBotClient bot, long chatId, int messageId, ILogger logger, CancellationToken ct)
	{
		try
		{
			await bot.DeleteMessage(chatId, messageId, ct);
		}
		catch (Telegram.Bot.Exceptions.ApiRequestException e)
		{
			// already deleted, or too old to delete; it is only clutter
			logger.LogInformation(e, "could not delete message {MessageId}", messageId);
		}
	}
}
