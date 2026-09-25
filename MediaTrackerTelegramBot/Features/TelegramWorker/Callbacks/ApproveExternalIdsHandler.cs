using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class ApproveExternalIdsHandler(ICoreApi api) : CallbackHandler<ApproveExternalIdsData>
{
	protected override async Task HandleAsync(ApproveExternalIdsData data, CallbackContext context, CancellationToken ct)
	{
		await api.ApproveTitleExternalIdResolution(data.Id, new ApproveExternalIdsDto($"telegram:{context.SenderId}"));

		await context.Bot.SendMessage(context.ChatId, "external ids approved", cancellationToken: ct);
	}
}
