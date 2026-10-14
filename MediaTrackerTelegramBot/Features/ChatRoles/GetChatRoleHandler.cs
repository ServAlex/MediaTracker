using MediaTrackerTelegramBot.DB;
using Microsoft.EntityFrameworkCore;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.ChatRoles;

public sealed class GetChatRoleHandler(BotContext dbContext) : CommandHandler("/getChatRole", "Show this chat's role")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var chat = await dbContext.ChatConfigs
			.FirstOrDefaultAsync(c => c.ChatId == context.ChatId, cancellationToken: ct);

		var reply = chat is null
			? "chat is not registered, equal to default role"
			: $"chat role: {chat.Role}";

		await context.Bot.SendMessage(context.ChatId, reply, cancellationToken: ct);
	}
}
