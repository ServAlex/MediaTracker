namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleDetailsPageHandler(TitleDetailsInList details) : CallbackHandler<TitleDetailsPageData>
{
	protected override async Task HandleAsync(TitleDetailsPageData data, CallbackContext context, CancellationToken ct) =>
		await (await details.RenderAsync(data.At, data.Filter)).EditAsync(context.Bot, context.ChatId, context.MessageId, ct);
}
