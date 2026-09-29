using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleRenameHandler(ICoreApi api) : CallbackHandler<TitleRenameData>
{
	// The id travels in a spoiler so the reply can be matched back to the title.
	protected override async Task HandleAsync(TitleRenameData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);

		await context.Bot.SendMessage(
			context.ChatId,
			$"Rename title <tg-spoiler>{data.Id}</tg-spoiler>:\n" +
			$"\n" +
			$"Reply to this message with new a name for\n" +
			$"{title.Name}({title.MainSourceLink})\n" +
			$"to rename it",
			parseMode: ParseMode.Html,
			cancellationToken: ct);
	}
}
