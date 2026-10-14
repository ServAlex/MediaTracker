using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
namespace MediaTrackerTelegramBot.Features.Duplicates.Verdicts;

public sealed class VerdictPageHandler(VerdictReviewPresenter presenter) : CallbackHandler<VerdictPageData>
{
	protected override async Task HandleAsync(VerdictPageData data, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(data.At, data.TitleId);
		await ReviewMessage.EditAsync(text, keyboard, context, ct);
	}
}
