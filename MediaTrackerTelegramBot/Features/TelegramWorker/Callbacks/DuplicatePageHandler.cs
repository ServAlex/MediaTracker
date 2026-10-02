namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class DuplicatePageHandler(DuplicateReviewPresenter presenter) : CallbackHandler<DuplicatePageData>
{
	protected override Task HandleAsync(DuplicatePageData data, CallbackContext context, CancellationToken ct) =>
		ReviewMessage.ShowAsync(presenter, data.At, data.Scope, context, ct);
}
