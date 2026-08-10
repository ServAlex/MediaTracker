using System.Text.Json;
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
		CancellationToken ct)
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
			// todo: make more thorough check
			var titles = await api.GetTitles(query:model.Title);
			if (titles.Count > 0)
			{
				await botClient.SendMessage(message.Chat.Id, "title already exists", cancellationToken: ct);
			}
			else
			{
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

				// report created title
				var title = await api.GetTitle(titleResult.Id);
				await SendTitleMessageAsync(botClient, message.Chat.Id, ct, title, dbContext);
			}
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
				cancellationToken: ct);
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
		CancellationToken ct)
	{
		if (data == "Cancel")
		{
			await botClient.AnswerCallbackQuery(callbackQueryId, cancellationToken: ct);
			return;
		}
		
		using var scope = services.CreateScope();
		var dbContext = scope.ServiceProvider.GetRequiredService<BotContext>();
		
		var deserialized = await ReplyDataCodec.DecodeAsync(data, dbContext);
		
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
		
				var chatRecord = dbContext.ChatConfigs.FirstOrDefault(c => c.ChatId == chatId);
				if (chatRecord is not null)
					chatRecord.Role = role.Role;
				else
					dbContext.ChatConfigs.Add(new ChatConfig { ChatId = chatId, Role = role.Role, ChatName = chatName });
		
				await dbContext.SaveChangesAsync(ct);
		
				await botClient.SendMessage(chatId, $"chat role set to {role.Role}", cancellationToken: ct);
				
				break;
			}
			case TitleDetailsData titleDetails:
			{
				// get title details
				var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
				var title = await api.GetTitle(titleDetails.Id);

				var message = $"{title.Name}\n" +
				              $"{string.Join(", ", title.Tags)}";
				
				await botClient.SendMessage(chatId, message, cancellationToken: ct);
				break;
			}
			case TitleSetStatusShowMenuData titleSetStatusShowMenuData:
			{
				await botClient.SendMessage(
					chatId, 
					"Set status for {todo}:", 
					replyMarkup: await GenerateSetStatusMenuMarkup(titleSetStatusShowMenuData.Id, dbContext),  
					cancellationToken: ct);
				
				break;
			}
			case TitleSetStatusData titleSetStatusData:
			{
				var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
				await api.SetTitleStatus(titleSetStatusData.Id, new SetTitleStatusDto(titleSetStatusData.S));
				
				var title = await api.GetTitle(titleSetStatusData.Id);
				await SendTitleMessageAsync(botClient, chatId, ct, title, dbContext);
				
				break;
			}
			case ListTitlesWithStatusData listTitlesWithStatusData:
			{
				var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
				var titles = await api.GetTitles(status:listTitlesWithStatusData.S);

				foreach (var title in titles)
				{
					await SendTitleMessageAsync(botClient, chatId, ct, title, dbContext);
				}
				break;
			}
			case null:
			{
				await botClient.SendMessage(chatId, "button expired, regenerate", cancellationToken: ct);
				break;
			}
			default:
				throw new NotSupportedException($"Unhandled reply type: {data.GetType()}");
		}
		
		await botClient.AnswerCallbackQuery(callbackQueryId, cancellationToken: ct);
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
		if (message.Text?.StartsWith("/setChatRole", StringComparison.CurrentCultureIgnoreCase) == true)
		{
			var chatId = message.Chat.Id;
			
			await botClient.SendMessage(
				chatId, 
				"Select chat role:", 
				replyMarkup: GenerateSetChatRoleReplyMarkup(), 
				cancellationToken: ct);
		}
		else if (message.Text?.StartsWith("/getChatRole", StringComparison.CurrentCultureIgnoreCase) == true)
		{
			using var scope = services.CreateScope();
			var dbContext = scope.ServiceProvider.GetRequiredService<BotContext>();

			var chat = await dbContext.ChatConfigs.FirstOrDefaultAsync(c => c.ChatId == message.Chat.Id, cancellationToken: ct);

			var reply = chat is null 
				? "chat is not registered, equal to default role" 
				: $"chat role: {chat.Role}";
			
			await botClient.SendMessage(message.Chat.Id, reply, cancellationToken: ct);
		}
		else if (message.Text?.StartsWith("/listAll", StringComparison.CurrentCultureIgnoreCase) == true)
		{
			using var scope = services.CreateScope();
			var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
			var dbContext = scope.ServiceProvider.GetRequiredService<BotContext>();
			
			var titles = await api.GetTitles();

			foreach (var title in titles)
			{
				await SendTitleMessageAsync(botClient, message.Chat.Id, ct, title, dbContext);
			}
		}
		else if (message.Text?.StartsWith("/listWithStatus", StringComparison.CurrentCultureIgnoreCase) == true)
		{
			using var scope = services.CreateScope();
			var dbContext = scope.ServiceProvider.GetRequiredService<BotContext>();
			
			var markup = await GenerateListWithStatusMarkupAsync(dbContext);
			await botClient.SendMessage(message.Chat.Id, "Pick status of titles to list:", replyMarkup:markup, cancellationToken: ct);
		}
		else if (message.Text?.StartsWith("/search", StringComparison.CurrentCultureIgnoreCase) == true)
		{
			//strip /search formessage
			var query = message.Text[7..].Trim();
			
			using var scope = services.CreateScope();
			var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
			var dbContext = scope.ServiceProvider.GetRequiredService<BotContext>();

			var titles = await api.GetTitles(query: query);
			
			foreach (var title in titles)
			{
				await SendTitleMessageAsync(botClient, message.Chat.Id, ct, title, dbContext);
			}
		}
		else if (message.Text?.StartsWith("/dropAll", StringComparison.CurrentCultureIgnoreCase) == true)
		{
			using var scope = services.CreateScope();
			var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
			await api.ResetDatabase();
		}
		else if (message.Text?.StartsWith("/dbInfo", StringComparison.CurrentCultureIgnoreCase) == true)
		{
			using var scope = services.CreateScope();
			var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
			var info = await api.GetDbInfo();
			await botClient.SendMessage(message.Chat.Id, info, cancellationToken: ct);
		}
		else if (message.Text?.StartsWith("/migrations", StringComparison.CurrentCultureIgnoreCase) == true)
		{
			using var scope = services.CreateScope();
			var api = scope.ServiceProvider.GetRequiredService<ICoreApi>();
			var info = await api.GetMigrationStatus();
			await botClient.SendMessage(message.Chat.Id, info, cancellationToken: ct);
		}
		else if (message.Text?.StartsWith("/help", StringComparison.CurrentCultureIgnoreCase) == true)
		{
			const string helpText = """
			                        /listAll

			                        /listWithStatus

			                        /search name

			                        /setChatRole

			                        /getChatRole
			                        
			                        /dbInfo
			                        
			                        /migrations

			                        /help
			                        """;
			await botClient.SendMessage(message.Chat.Id, helpText, cancellationToken: ct);
		}
		
	}

	private static InlineKeyboardMarkup GenerateSetChatRoleReplyMarkup()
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

	private static async Task<InlineKeyboardMarkup> GenerateSetStatusMenuMarkup(Guid id, BotContext dbContext)
	{
		var availableStatuses = Enum.GetValues<TitleStatus>();
		var markup = await Task.WhenAll(
			availableStatuses.Select(async s => new List<InlineKeyboardButton>
			{
				InlineKeyboardButton.WithCallbackData(
					Enum.GetName(s) ?? "noname",
					await ReplyDataCodec.EncodeAsync(new TitleSetStatusData(id, s), dbContext))
			}).ToList());

		return new InlineKeyboardMarkup(markup);
	}
	
	private static async Task SendTitleMessageAsync(ITelegramBotClient botClient, long chatId, CancellationToken ct,
		TitleDto title, BotContext dbContext)
	{
		var text = $"{title.Name} ({title.Status})\n{title.MainSourceName}\n{title.MainSourceLink}";
		var markup = await GenerateTitleReplyMarkupAsync(title, dbContext);
		await botClient.SendMessage(
			chatId, 
			text, 
			replyMarkup:markup, 
			linkPreviewOptions:new LinkPreviewOptions{IsDisabled = true}, 
			cancellationToken: ct);
	}

	private static async Task<InlineKeyboardMarkup> GenerateTitleReplyMarkupAsync(TitleDto title, BotContext dbContext)
	{
		return new InlineKeyboardMarkup(
			new List<InlineKeyboardButton>
			{
				InlineKeyboardButton.WithCallbackData(
					"Show details",
					await ReplyDataCodec.EncodeAsync(new TitleDetailsData(title.Id), dbContext)),
				InlineKeyboardButton.WithCallbackData(
					"Set status ...",
					await ReplyDataCodec.EncodeAsync(new TitleSetStatusShowMenuData(title.Id), dbContext)),
			});
	}

	private static async Task<InlineKeyboardMarkup> GenerateListWithStatusMarkupAsync(BotContext dbContext)
	{
		var availableStatuses = Enum.GetValues<TitleStatus>();
		var markup = await Task.WhenAll(
			availableStatuses.Select(async s => new List<InlineKeyboardButton>
			{
				InlineKeyboardButton.WithCallbackData(
					Enum.GetName(s) ?? "noname",
					await ReplyDataCodec.EncodeAsync(new ListTitlesWithStatusData(s), dbContext))
			}).ToList());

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
}