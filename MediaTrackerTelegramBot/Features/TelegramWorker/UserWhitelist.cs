using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// Who may drive the bot. Anything that cannot be attributed to a listed user is dropped,
/// including channel posts, which carry no sender.
/// </summary>
public sealed class UserWhitelist(long[] allowedUserIds)
{
	public bool Allows(Update update) => SenderId(update) is { } sender && allowedUserIds.Contains(sender);

	private static long? SenderId(Update update) => update switch
	{
		{ Message.From: { } from } => from.Id,
		{ EditedMessage.From: { } from } => from.Id,
		{ CallbackQuery.From: { } from } => from.Id,
		{ MyChatMember.From: { } from } => from.Id,
		{ ChatMember.From: { } from } => from.Id,
		{ ChatJoinRequest.From: { } from } => from.Id,
		{ InlineQuery.From: { } from } => from.Id,
		{ ChosenInlineResult.From: { } from } => from.Id,
		{ MessageReaction.User: { } user } => user.Id,
		{ PollAnswer.User: { } user } => user.Id,
		_ => null
	};
}
