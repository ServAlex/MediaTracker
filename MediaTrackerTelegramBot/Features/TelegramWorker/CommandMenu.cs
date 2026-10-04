using MediaTrackerTelegramBot.Features.TelegramWorker.Messages;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>The commands Telegram suggests when "/" is typed, read from the handlers themselves.</summary>
public sealed class CommandMenu(IServiceProvider services)
{
	public async Task PublishAsync(ITelegramBotClient bot, CancellationToken ct)
	{
		var commands = services.GetServices<IMessageHandler>()
			.OfType<CommandHandler>()
			.Where(c => c.Suggested)
			.OrderBy(c => c.Command, Alphabetical.Comparer)
			// Telegram accepts only lowercase names here; matching ignores case anyway.
			.Select(c => new BotCommand { Command = c.Command.TrimStart('/').ToLowerInvariant(), Description = c.Description });

		await bot.SetMyCommands(commands, cancellationToken: ct);
		await bot.SetChatMenuButton(menuButton: new MenuButtonCommands(), cancellationToken: ct);
	}
}
