namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>A new message, so the list it was opened from stays to open another.</summary>
public sealed class TitleDetailsFromListHandler(TitleDetailsInList details) : CallbackHandler<TitleDetailsFromListData>
{
	protected override async Task HandleAsync(TitleDetailsFromListData data, CallbackContext context, CancellationToken ct) =>
		await (await details.RenderAsync(data.At, data.Filter)).SendAsync(context.Bot, context.ChatId, ct);
}
