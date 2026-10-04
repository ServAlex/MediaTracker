using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class SetChatRoleHandler(ReplyMarkupFactory markup) : CommandHandler("/setChatRole", "Set this chat's role")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct) =>
		await context.Bot.SendMessage(
			context.ChatId,
			"Select chat role:",
			replyMarkup: await markup.SetChatRoleAsync(),
			cancellationToken: ct);
}
