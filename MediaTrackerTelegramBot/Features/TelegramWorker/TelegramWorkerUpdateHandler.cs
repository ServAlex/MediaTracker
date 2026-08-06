using System.Text.Json;
using System.Text.Json.Serialization;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Entities;
using MediaTrackerTelegramBot.DB.Enums;
using MediaTrackerTelegramBot.Models;
using Microsoft.EntityFrameworkCore;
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
		logger.LogInformation($"handling update {update.Type}");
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
		var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
		
		var chatRecord = dbContext.ChatConfigs.FirstOrDefault(c => c.ChatId == message.Chat.Id);
		if (chatRecord is not null && chatRecord.Role != ChatRole.Default)
		{
			// todo: check if exists
			
			var titleResult = await api.CreateTitle(
				new CreateTitleDto(
					model.Title,
					TitleStatus.NotDecided,
					null,
					model.Tags,
					null,
					null
				)
			);

			var sourceResult = await api.CreateSource(titleResult.Id,
				new CreateTitleSourceDto(
					model.PostLink,
					model.ChannelName,
					model.ChannelId,
					model.OriginalDate,
					model.Links,
					model.Tags)
			);
		}
		else
		{
			var titles = await api.GetTitles(query:model.Title);

			var notRegistered = "not registered";
			var status = titles.Count > 0 ? string.Join(", ", titles.Select(s => s.Status).ToList()) : notRegistered;
			
			await botClient.SendMessage(message.Chat.Id, 
				$"title: {model.Title}\n" +
				$"postLink: {model.PostLink}\n" +
				$"channelId: {model.ChannelId}\n" +
				$"channelName: {model.ChannelName}\n" +
				$"forwardedDate: {model.ForwardedDate}\n" +
				$"originalDate: {model.OriginalDate}\n" +
				$"tags: \n{string.Join("\n", model.Tags)}\n" +
				$"links: \n{string.Join("\n", model.Links)}\n" +
				$"status: \n{status}", 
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
		
		var deserialized = JsonSerializer.Deserialize<ReplyData>(data)!;
		
		switch (deserialized)
		{
			case SetRoleData setRole:
			{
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
				
				break;
			}
			case TitleDetailsData titleDetails:
			{
				// get title details
				using var scope = services.CreateScope();
				var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
				var title = await api.GetTitle(titleDetails.Id);

				var message = $"{title.Name}\n" +
				              $"{string.Join(", ", title.Tags)}";
				
				await botClient.AnswerCallbackQuery(callbackQueryId, cancellationToken: cancellationToken);
				await botClient.SendMessage(chatId, message, cancellationToken: cancellationToken);
				break;
			}

			default:
				throw new NotSupportedException($"Unhandled reply type: {data.GetType()}");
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

	private async Task HandleMessageAsync(
		ITelegramBotClient botClient, 
		Message message, 
		CancellationToken ct)
	{
		if (message.Text?.StartsWith("/setChatRole") == true)
		{
			var chatId = message.Chat.Id;
			
			await botClient.SendMessage(
				chatId, 
				"Select chat role:", 
				replyMarkup: GenerateReplyMarkup(), 
				cancellationToken: ct);
		}
		else if (message.Text?.StartsWith("/getChatRole") == true)
		{
			using var scope = services.CreateScope();
			var dbContext = scope.ServiceProvider.GetRequiredService<BotContext>();

			var chat = await dbContext.ChatConfigs.FirstOrDefaultAsync(c => c.ChatId == message.Chat.Id, cancellationToken: ct);

			var reply = chat is null 
				? "chat is not registered, equal to default role" 
				: $"chat role: {chat.Role}";
			
			await botClient.SendMessage(message.Chat.Id, reply, cancellationToken: ct);
		}
		else if (message.Text?.StartsWith("/list") == true)
		{
			using var scope = services.CreateScope();
			var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
			
			var titles = await api.GetTitles();

			foreach (var title in titles)
			{
				var text = $"{title.Name} ({title.Status})";
				var markup = GenerateTitleReplyMarkup(title);
				await botClient.SendMessage(message.Chat.Id, text, replyMarkup:markup, cancellationToken: ct);
			}
		}
	}

	private static InlineKeyboardMarkup GenerateReplyMarkup()
	{
		var availableRoles = Enum.GetValues<ChatRole>();
			
		var markup = availableRoles
			.Select(r => new List<InlineKeyboardButton>
			{
				InlineKeyboardButton.WithCallbackData(
					Enum.GetName(r) ?? "noname", 
					JsonSerializer.Serialize<ReplyData>(new SetRoleData(r)))
			})
			.ToList();
		markup.Add([InlineKeyboardButton.WithCallbackData("Cancel", "cancel")]);
		
		return new InlineKeyboardMarkup(markup);
	}

	private static InlineKeyboardMarkup GenerateTitleReplyMarkup(TitleDto title)
	{
		var data = new TitleDetailsData(title.Id);
		return new InlineKeyboardMarkup(
			new List<InlineKeyboardButton>
			{ 
				InlineKeyboardButton.WithCallbackData(
				"Show details",
				JsonSerializer.Serialize<ReplyData>(data))
			});
	}

	public Task HandleErrorAsync(
		ITelegramBotClient botClient, 
		Exception exception, 
		CancellationToken cancellationToken)
	{
		logger.LogError(exception, "error handling update");
		return Task.CompletedTask;
	}

	[JsonPolymorphic(TypeDiscriminatorPropertyName = "t")]
	[JsonDerivedType(typeof(SetRoleData), typeDiscriminator: "setRole")]
	[JsonDerivedType(typeof(TitleDetailsData), typeDiscriminator: "tdet")]
	private abstract record ReplyData;
	private record SetRoleData(ChatRole Role) : ReplyData;
	private record TitleDetailsData(Guid Id) : ReplyData;
}