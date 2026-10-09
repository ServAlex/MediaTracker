using MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;
using MediaTrackerTelegramBot.Features.TelegramWorker.Forwarded;
using MediaTrackerTelegramBot.Features.TelegramWorker.Inline;
using MediaTrackerTelegramBot.Features.TelegramWorker.Messages;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public class TelegramWorkerUpdateHandler(
	ILogger<TelegramWorkerUpdateHandler> logger,
	UserWhitelist whitelist,
	ForwardedReleaseHandler forwarded,
	CallbackDispatcher callbacks,
	MessageDispatcher messages,
	InlineQueryHandler inlineQueries)
{
	/// <summary>A forwarded release: the same test the first arms of the switch below make.</summary>
	public static bool IsForwardedRelease(Update update) =>
		update is { Message: { ForwardFromChat: not null, ForwardFromMessageId: not null } }
			or { ChannelPost: { ForwardFromChat: not null, ForwardFromMessageId: not null } };

	public async Task HandleUpdateAsync(
		ITelegramBotClient botClient, 
		Update update, 
		CancellationToken cancellationToken)
	{
		if (!whitelist.Allows(update))
		{
			logger.LogWarning($"dropping update {update.Type}: sender is not whitelisted");
			return;
		}

		logger.LogInformation($"handling update {update.Type}");
		try
		{
			await (update switch
			{
				{ Message : { ForwardFromChat: {} originChat, ForwardFromMessageId: {} messageId} message} => 
					forwarded.HandleAsync(botClient, message, originChat, messageId, cancellationToken),
				{ ChannelPost : { ForwardFromChat: {} originChat, ForwardFromMessageId: {} messageId} message} =>
					forwarded.HandleAsync(botClient, message, originChat, messageId, cancellationToken),
				
				{ 
					Message: 
					{ Type: MessageType.NewChatTitle or MessageType.NewChatPhoto } or 
					{ Type: MessageType.NewChatMembers } or
					{ Type: MessageType.GroupChatCreated or MessageType.ChannelChatCreated } 
				} or { 
					ChannelPost: 
					{ Type: MessageType.NewChatTitle or MessageType.NewChatPhoto } or 
					{ Type: MessageType.NewChatMembers } or
					{ Type: MessageType.GroupChatCreated or MessageType.ChannelChatCreated } 
				}
					=>
					IgnoreUpdate(update),
				
				{ Message : {} message } => 
					messages.DispatchAsync(new MessageContext(botClient, message), cancellationToken),
				{ ChannelPost : {} message } => 
					messages.DispatchAsync(new MessageContext(botClient, message), cancellationToken),
				
				{ CallbackQuery: { Data: {} data, Message: {} origin, Id : {} callbackQueryId, From: {} sender}} => 
					callbacks.DispatchAsync(
						new CallbackContext(
							botClient,
							origin.Chat.Id,
							origin.Chat.Title ?? origin.Chat.Username!,
							callbackQueryId,
							sender.Id,
							origin.MessageId),
						data,
						cancellationToken),
				
				{ InlineQuery: {} inlineQuery } =>
					inlineQueries.HandleAsync(botClient, inlineQuery, cancellationToken),

				{ Type: UpdateType.MyChatMember } => 
					IgnoreUpdate(update),
				_ => 
					HandleRestAsync(botClient, update, cancellationToken)
			});
		}
		catch (Exception e)
		{
			logger.LogError(e, $"failed to handle tg update {update.Type}");
			// A button answers its own failure; a message has nothing else to say it failed.
			if (update.Message is { } message) await ReportFailureAsync(botClient, message, cancellationToken);
			throw;
		}
	}
	
	private async Task ReportFailureAsync(ITelegramBotClient botClient, Message message, CancellationToken ct)
	{
		try
		{
			await botClient.SendMessage(
				message.Chat.Id, "Something went wrong handling that message", replyParameters: message.MessageId, cancellationToken: ct);
		}
		catch (Exception e)
		{
			// swallowed: the failure being reported is the one to rethrow
			logger.LogError(e, "failed to report a failed update");
		}
	}

	private Task IgnoreUpdate(Update update)
	{
		logger.LogInformation($"ignoring update {update.Type}");
		return Task.CompletedTask;
	}

	private static Task HandleRestAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
	{
		throw new NotImplementedException();
	}
	
	public Task HandleErrorAsync(
		ITelegramBotClient botClient, 
		Exception exception, 
		CancellationToken cancellationToken)
	{
		logger.LogError(exception, "error handling update");
		return Task.CompletedTask;
	}
}