using MediaTrackerContracts.Titles;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.ExternalIds.Add;

/// <summary>Adds the entry picked; the entries to pick from become the title added.</summary>
public sealed class PickEntryHandler(TitleAdder adder) : CallbackHandler<PickEntryData>
{
	protected override async Task HandleAsync(PickEntryData data, CallbackContext context, CancellationToken ct)
	{
		if (await adder.AddAsync(ExternalIdSource.AniList, data.AniListId, $"telegram:{context.SenderId}") is not { } added)
		{
			await context.Bot.SendMessage(context.ChatId, $"AniList has no entry {data.AniListId}", cancellationToken: ct);
			return;
		}

		await added.EditAsync(context.Bot, context.ChatId, context.MessageId, ct);
	}
}
