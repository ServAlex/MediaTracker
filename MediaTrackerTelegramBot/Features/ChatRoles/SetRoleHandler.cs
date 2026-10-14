using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Entities;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.ChatRoles;

public sealed class SetRoleHandler(BotContext dbContext) : CallbackHandler<SetRoleData>
{
	protected override async Task HandleAsync(SetRoleData data, CallbackContext context, CancellationToken ct)
	{
		var chatRecord = dbContext.ChatConfigs.FirstOrDefault(c => c.ChatId == context.ChatId);
		if (chatRecord is not null)
			chatRecord.Role = data.Role;
		else
			dbContext.ChatConfigs.Add(new ChatConfig
			{
				ChatId = context.ChatId,
				Role = data.Role,
				ChatName = context.ChatName
			});

		await dbContext.SaveChangesAsync(ct);

		await context.Bot.SendMessage(context.ChatId, $"chat role set to {data.Role}", cancellationToken: ct);
	}
}
