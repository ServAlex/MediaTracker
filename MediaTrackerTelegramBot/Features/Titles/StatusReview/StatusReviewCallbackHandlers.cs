using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Titles.StatusReview;

public sealed class StatusReviewStartHandler(StatusReviewPresenter presenter) : CallbackHandler<StatusReviewStartData>
{
	protected override async Task HandleAsync(StatusReviewStartData data, CallbackContext context, CancellationToken ct) =>
		await (await presenter.RenderAsync(0, data.Of)).SendAsync(context.Bot, context.ChatId, ct);
}

public sealed class StatusReviewPageHandler(StatusReviewPresenter presenter) : CallbackHandler<StatusReviewPageData>
{
	protected override async Task HandleAsync(StatusReviewPageData data, CallbackContext context, CancellationToken ct) =>
		await (await presenter.RenderAsync(data.At, data.Of)).EditAsync(context.Bot, context.ChatId, context.MessageId, ct);
}

public sealed class StatusReviewSetHandler(ICoreApi api, StatusReviewPresenter presenter) : CallbackHandler<StatusReviewSetData>
{
	protected override async Task HandleAsync(StatusReviewSetData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		await api.SetTitleStatus(data.Id, new SetTitleStatusDto(data.To));

		// A title given another status leaves the list, so the next one takes its position.
		var next = title.Status == data.Of && data.To == data.Of ? data.At + 1 : data.At;
		var note = $"<i>{Escape(title.DisplayName)}\n{title.Status} -> <b>{data.To}</b></i>";

		await (await presenter.RenderAsync(next, data.Of, note)).EditAsync(context.Bot, context.ChatId, context.MessageId, ct);
	}
}
