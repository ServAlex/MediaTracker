using System.Text.Json;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Entities;
using MediaTrackerTelegramBot.DB.Enums;
using MediaTrackerTelegramBot.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public class TelegramWorkerUpdateHandler(ILogger<TelegramWorkerUpdateHandler> logger, IServiceProvider services)
{
	public async Task HandleUpdateAsync(
		ITelegramBotClient botClient, 
		Update update, 
		CancellationToken cancellationToken)
	{
		try
		{
			await (update switch
			{
				{ Message : { ForwardFromChat: {} originChat, ForwardFromMessageId: {} messageId} message} => 
					HandleForwardedAsync(botClient, message, originChat, messageId, cancellationToken),
				{ ChannelPost : { ForwardFromChat: {} originChat, ForwardFromMessageId: {} messageId} message} =>
					HandleForwardedAsync(botClient, message, originChat, messageId, cancellationToken),
				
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
					HandleMessageAsync(botClient, message, cancellationToken),
				{ ChannelPost : {} message } => 
					HandleMessageAsync(botClient, message, cancellationToken),
				
				{ CallbackQuery: { Data: {} data, Message.Chat: {} chat, Id : {} callbackQueryId}} => 
					HandleCallbackQueryWithDataAsync(botClient, chat.Id, chat.Title ?? chat.Username!, data, callbackQueryId, cancellationToken),
				
				{ Type: UpdateType.MyChatMember } => 
					IgnoreUpdate(update),
				_ => 
					HandleRestAsync(botClient, update, cancellationToken)
			});
		}
		catch (Exception e)
		{
			logger.LogError(e, $"failed to handle tg update {update.Type}");
			throw;
		}
	}

	private async Task HandleForwardedAsync(
		ITelegramBotClient botClient,
		Message message, 
		Chat originChat, 
		int messageId, 
		CancellationToken cancellationToken)
	{
		var link = GetOriginalMessageLink(originChat, messageId);
		var text = message.Text ?? message.Caption;
		
		var model = new ReleaseFromTelegram()
		{
			Title = GetTitle(message, link),
			PostLink = link,
			ChannelId = originChat.Username!,
			ChannelName = originChat.Title ?? originChat.Username!,
			Tags = text is null ? [] : 
				GetMessageEntities(message)
				.Where(e => e.Type == MessageEntityType.Hashtag)
				.Select(e => GetEntityText(text, e))
				.ToList(),
			Links = text is null ? [] :
				GetMessageEntities(message)
				.Where(e => e.Type == MessageEntityType.TextLink )
				.Select(e => e.Url ?? "")
				.ToList(),
			ForwardedDate = message.Date,
			OriginalDate = message.ForwardDate ?? message.Date,
		};
		
		using var scope = services.CreateScope();
		var dbContext = scope.ServiceProvider.GetRequiredService<BotContext>();
		
		var chatRecord = dbContext.ChatConfigs.FirstOrDefault(c => c.ChatId == message.Chat.Id);
		if (chatRecord is not null && chatRecord.Role != ChatRole.Default)
		{
			// todo:
			// send to api
		}
		else
		{
			// todo:
			// get status
			await botClient.SendMessage(message.Chat.Id, 
				$"title: {model.Title}\n" +
				$"postLink: {model.PostLink}\n" +
				$"channelId: {model.ChannelId}\n" +
				$"channelName: {model.ChannelName}\n" +
				$"forwardedDate: {model.ForwardedDate}\n" +
				$"originalDate: {model.OriginalDate}\n" +
				$"tags: \n{string.Join("\n", model.Tags)}\n" +
				$"links: \n{string.Join("\n", model.Links)}\n", 
				cancellationToken: cancellationToken);
		}
	}

	private static string GetTitle(Message message, string backupValue)
	{
		var text = message.Text ?? message.Caption;

		var firstHashtag = 
			GetMessageEntities(message)
			.FirstOrDefault(e => e.Type == MessageEntityType.Hashtag);
		
		if (firstHashtag is null || text is null)
		{
			return backupValue;
		}
		
		return GetEntityText(text, firstHashtag)[1..].Replace('_', ' ');
	}

	private static List<MessageEntity> GetMessageEntities(Message message) => message switch
	{
		{ CaptionEntities: { } entities } => [..entities],
		{ Entities: { } entities } => [..entities],
		_ => []
	};
		

	private static string GetOriginalMessageLink(Chat originChat, int messageId) => 
		$"https://t.me/{originChat.Username}/{messageId}";

	private static string GetEntityText(string text, MessageEntity entity) => 
		text.Substring(entity.Offset, entity.Length);
	
	private async Task HandleCallbackQueryWithDataAsync(
		ITelegramBotClient botClient, 
		long chatId, 
		string chatName, 
		string data, 
		string callbackQueryId, 
		CancellationToken cancellationToken)
	{
		if (data == "Cancel")
		{
			await botClient.AnswerCallbackQuery(callbackQueryId, cancellationToken: cancellationToken);
			return;
		}
		
		var role = JsonSerializer.Deserialize<SetRoleData>(data);
		if (role is null)
		{
			logger.LogError($"invalid callback data {data}");
			return;
		}
			
		using var scope = services.CreateScope();
		var dbContext = scope.ServiceProvider.GetRequiredService<BotContext>();
		
		var chatRecord = dbContext.ChatConfigs.FirstOrDefault(c => c.ChatId == chatId);
		if (chatRecord is not null)
			chatRecord.Role = role.Role;
		else
			dbContext.ChatConfigs.Add(new ChatConfig { ChatId = chatId, Role = role.Role, ChatName = chatName });
		
		await dbContext.SaveChangesAsync(cancellationToken);
		
		await botClient.AnswerCallbackQuery(callbackQueryId, cancellationToken: cancellationToken);
		await botClient.SendMessage(chatId, $"chat role set to {role.Role}", cancellationToken: cancellationToken);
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

	private Task HandleMessageAsync(
		ITelegramBotClient botClient, 
		Message message, 
		CancellationToken cancellationToken)
	{
		if (message.Text?.StartsWith("/setChatRole") == true)
		{
			var chatId = message.Chat.Id;
			
			botClient.SendMessage(
				chatId, 
				"Select chat role:", 
				replyMarkup: GenerateReplyMarkup(), 
				cancellationToken: cancellationToken);
		}
		else if (message.Text?.StartsWith("/getChatRole") == true)
		{
			using var scope = services.CreateScope();
			var dbContext = scope.ServiceProvider.GetRequiredService<BotContext>();

			var chat = dbContext.ChatConfigs.FirstOrDefault(c => c.ChatId == message.Chat.Id);

			var reply = chat is null 
				? "chat is not registered, equal to default role" 
				: $"chat role: {chat.Role}";
			
			botClient.SendMessage(message.Chat.Id, reply, cancellationToken: cancellationToken);
		}
		
		return Task.CompletedTask;
	}

	private static InlineKeyboardMarkup GenerateReplyMarkup()
	{
		var availableRoles = Enum.GetValues<ChatRole>();
			
		var markup = availableRoles
			.Select(r => new List<InlineKeyboardButton>
			{
				InlineKeyboardButton.WithCallbackData(
					Enum.GetName(r) ?? "noname", 
					JsonSerializer.Serialize(new SetRoleData(r)))
			})
			.ToList();
		markup.Add([InlineKeyboardButton.WithCallbackData("Cancel", "cancel")]);
		
		return new InlineKeyboardMarkup(markup);
	}

	public Task HandleErrorAsync(
		ITelegramBotClient botClient, 
		Exception exception, 
		CancellationToken cancellationToken)
	{
		logger.LogError(exception, "error handling update");
		return Task.CompletedTask;
	}

	private record SetRoleData(ChatRole Role, string Type = "setRole");
}