using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using MediaTrackerTelegramBot.Messaging.Commands;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Sources;

/// <summary>Asks for a link to add as a source; <see cref="AddSourceReplyHandler"/> takes the reply.</summary>
public sealed class AddSourcePromptHandler(ICoreApi api) : CallbackHandler<AddSourceData>
{
	protected override async Task HandleAsync(AddSourceData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);

		await context.Bot.SendMessage(
			context.ChatId,
			$"{ReplyPrompt.AddSource.Heading([data.Id], new DetailsOrigin(context.MessageId, data.In))}\n" +
			$"<b>{Escape(title.DisplayName)}</b>\n" +
			"\n" +
			"Reply to this message with a link to add as a source",
			parseMode: ParseMode.Html,
			replyMarkup: new ForceReplyMarkup { InputFieldPlaceholder = "https://…" },
			cancellationToken: ct);
	}
}
