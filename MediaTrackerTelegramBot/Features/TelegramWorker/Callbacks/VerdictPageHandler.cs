namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class VerdictPageHandler(VerdictReviewPresenter presenter) : CallbackHandler<VerdictPageData>
{
	protected override async Task HandleAsync(VerdictPageData data, CallbackContext context, CancellationToken ct)
	{
		var (text, keyboard) = await presenter.RenderAsync(data.At, data.TitleId);
		await ReviewMessage.EditAsync(text, keyboard, context, ct);
	}
}
