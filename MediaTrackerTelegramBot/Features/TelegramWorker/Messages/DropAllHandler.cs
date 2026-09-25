using MediaTrackerContracts;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class DropAllHandler(ICoreApi api) : CommandHandler("/dropAll")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct) =>
		await api.ResetDatabase();
}
