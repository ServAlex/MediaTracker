using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Features.Inline;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Commands;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Titles.Tags;

/// <summary>
/// Asks for a tag for one title or several; <see cref="Messages.AddTagReplyHandler"/> takes the
/// reply, <see cref="InlineQueryHandler"/> suggests one.
/// </summary>
public sealed class AddTagPrompt(BotIdentity identity)
{
	/// <param name="titles">Listed one per line in this order.</param>
	/// <param name="origin">The details it was asked from, which the tag added redraws.</param>
	public async Task SendAsync(
		ITelegramBotClient bot, long chatId, IReadOnlyList<TitleDto> titles, CancellationToken ct, DetailsOrigin? origin = null)
	{
		var me = await identity.GetAsync(bot, ct);

		await bot.SendMessage(
			chatId,
			$"{ReplyPrompt.AddTag.Heading(titles.Select(t => t.Id), origin)}\n" +
			string.Concat(titles.Select(t => $"<b>{Escape(t.DisplayName)}</b>\n")) +
			"\n" +
			$"Reply with @{me.Username} #, then the start of a tag, to pick an existing one, or type a new tag",
			parseMode: ParseMode.Html,
			replyMarkup: new ForceReplyMarkup { InputFieldPlaceholder = $"@{me.Username} #tag" },
			cancellationToken: ct);
	}
}
