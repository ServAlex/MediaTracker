using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Features.Inline;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using MediaTrackerTelegramBot.Messaging.Commands;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Duplicates.Absorb;

/// <summary>Asks for the title to merge with this one; <see cref="Messages.AbsorbReplyHandler"/> takes the reply.</summary>
public sealed class AbsorbPromptHandler(ICoreApi api, BotIdentity identity) : CallbackHandler<AbsorbPromptData>
{
	protected override async Task HandleAsync(AbsorbPromptData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var me = await identity.GetAsync(context.Bot, ct);

		await context.Bot.SendMessage(
			context.ChatId,
			$"{ReplyPrompt.Absorb.Heading(data.Id)}\n" +
			$"<b>{Escape(title.DisplayName)}</b>\n" +
			"\n" +
			$"Reply with @{me.Username} %, then the start of its name, and pick the duplicate",
			parseMode: ParseMode.Html,
			replyMarkup: new ForceReplyMarkup { InputFieldPlaceholder = $"@{me.Username} %title" },
			cancellationToken: ct);
	}
}
