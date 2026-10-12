using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Inline;

/// <summary>The bot's own user, asked of Telegram once.</summary>
public sealed class BotIdentity
{
	private Task<User>? _me;

	public Task<User> GetAsync(ITelegramBotClient bot, CancellationToken ct) => _me ??= bot.GetMe(ct);
}
