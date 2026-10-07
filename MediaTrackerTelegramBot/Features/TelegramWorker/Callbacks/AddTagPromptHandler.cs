using MediaTrackerContracts;
using MediaTrackerTelegramBot.Features.TelegramWorker.Inline;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>Asks for a tag; <see cref="Messages.AddTagReplyHandler"/> takes the reply, <see cref="Inline.InlineQueryHandler"/> suggests one.</summary>
public sealed class AddTagPromptHandler(ICoreApi api, BotIdentity identity) : CallbackHandler<AddTagData>
{
	protected override async Task HandleAsync(AddTagData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var me = await identity.GetAsync(context.Bot, ct);

		await context.Bot.SendMessage(
			context.ChatId,
			$"{ReplyPrompt.AddTag.Heading(data.Id)}\n" +
			$"<b>{Escape(title.Shown())}</b>\n" +
			"\n" +
			$"Reply with @{me.Username} #, then the start of a tag, to pick an existing one, or type a new tag",
			parseMode: ParseMode.Html,
			replyMarkup: new ForceReplyMarkup { InputFieldPlaceholder = $"@{me.Username} #tag" },
			cancellationToken: ct);
	}
}
