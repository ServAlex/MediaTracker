using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Inline;

/// <summary>The bot's own user, asked of Telegram once.</summary>
public sealed class BotIdentity
{
	private Task<User>? me;

	public Task<User> GetAsync(ITelegramBotClient bot, CancellationToken ct) => me ??= bot.GetMe(ct);
}
