using MediaTrackerContracts;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class DropAllHandler(ICoreApi api) : CommandHandler("/dropAll", "Delete every title")
{
	// Deletes every title; not something to advertise.
	public override bool Listed => false;

	public override async Task HandleAsync(MessageContext context, CancellationToken ct) =>
		await api.ResetDatabase();
}
