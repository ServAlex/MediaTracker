using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
namespace MediaTrackerTelegramBot.Features.Duplicates;

public sealed class DuplicatePageHandler(DuplicateReviewPresenter presenter) : CallbackHandler<DuplicatePageData>
{
	protected override Task HandleAsync(DuplicatePageData data, CallbackContext context, CancellationToken ct) =>
		ReviewMessage.ShowAsync(presenter, data.At, data.Scope, context, ct);
}
