using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Commands;
using MediaTrackerTelegramBot.DB.Enums;

namespace MediaTrackerTelegramBot.Features.ChatRoles;

public sealed class SetChatRoleHandler(Keyboards keyboards) : CommandHandler("/setChatRole", "Set this chat's role")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct) =>
		await context.Bot.SendMessage(
			context.ChatId,
			"Select chat role:",
			replyMarkup: await keyboards.ColumnAsync(
				Enum.GetValues<ChatRole>().Select(role => (Enum.GetName(role) ?? "noname", (ReplyData)new SetRoleData(role)))),
			cancellationToken: ct);
}
