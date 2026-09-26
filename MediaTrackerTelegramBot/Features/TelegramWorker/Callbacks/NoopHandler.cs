namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>A button that does nothing; the dispatcher still answers the query.</summary>
public sealed class NoopHandler : CallbackHandler<NoopData>
{
	protected override Task HandleAsync(NoopData data, CallbackContext context, CancellationToken ct) =>
		Task.CompletedTask;
}
