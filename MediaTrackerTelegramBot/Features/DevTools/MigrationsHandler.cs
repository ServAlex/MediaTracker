using MediaTrackerContracts;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.DevTools;

public sealed class MigrationsHandler(ICoreApi api) : CommandHandler("/migrations", "Show database migration status")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct) =>
		await context.Bot.SendMessage(context.ChatId, await api.GetMigrationStatus(), cancellationToken: ct);
}
