using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class StartHandler() : CommandHandler("/start")
{
	// Telegram's own entry point, sent by the client rather than typed.
	public override bool Listed => false;

	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		await context.Bot.SetMyCommands([
			new BotCommand { Command = "/listall", Description = "List all titles" },
			new BotCommand { Command = "/listwithstatus", Description = "List titles by status" }
		], cancellationToken: ct);

		await context.Bot.SetChatMenuButton(menuButton: new MenuButtonCommands(), cancellationToken: ct);
	}
}
