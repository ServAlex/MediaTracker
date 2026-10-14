using MediaTrackerContracts;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Titles.Tags;

public sealed class AddTagPromptHandler(ICoreApi api, AddTagPrompt prompt) : CallbackHandler<AddTagData>
{
	protected override async Task HandleAsync(AddTagData data, CallbackContext context, CancellationToken ct) =>
		await prompt.SendAsync(
			context.Bot, context.ChatId, [await api.GetTitle(data.Id)], ct, new DetailsOrigin(context.MessageId, data.In));
}
