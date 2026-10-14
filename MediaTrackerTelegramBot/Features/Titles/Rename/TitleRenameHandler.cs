using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.Titles.Rename;

public sealed class TitleRenameHandler(ICoreApi api) : CallbackHandler<TitleRenameData>
{
	protected override async Task HandleAsync(TitleRenameData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);

		await context.Bot.SendMessage(
			context.ChatId,
			$"{ReplyPrompt.Rename.Heading([data.Id], new DetailsOrigin(context.MessageId, data.In))}\n" +
			$"\n" +
			$"Reply to this message with new a name for\n" +
			$"{title.Name}({title.MainSourceLink})\n" +
			$"to rename it",
			parseMode: ParseMode.Html,
			// the source link is there to tell which title it is, not to preview
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			replyMarkup: new ForceReplyMarkup { InputFieldPlaceholder = "New name" },
			cancellationToken: ct);
	}
}
