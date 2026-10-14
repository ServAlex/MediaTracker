using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.Titles.Details;

/// <summary>
/// The answer to a reply whose result redrew the details it was asked from: those may be far up,
/// so it quotes them, and tapping the quote goes there.
/// </summary>
public static class DetailsUpdated
{
	/// <param name="what">HTML: what was done.</param>
	public static Task SayAsync(MessageContext context, DetailsOrigin origin, string what, CancellationToken ct) =>
		context.Bot.SendMessage(
			context.ChatId,
			$"{what}: the details are updated",
			parseMode: ParseMode.Html,
			replyParameters: new ReplyParameters { MessageId = origin.MessageId, AllowSendingWithoutReply = true },
			cancellationToken: ct);
}
