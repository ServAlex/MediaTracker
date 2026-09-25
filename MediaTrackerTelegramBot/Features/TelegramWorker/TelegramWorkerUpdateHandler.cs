using MediaTracker.Ai.ReleaseParsing;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Enums;
using MediaTrackerTelegramBot.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

using MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;
using MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public class TelegramWorkerUpdateHandler(
	ILogger<TelegramWorkerUpdateHandler> logger,
	BotContext dbContext,
	ICoreApi api,
	IReleaseParser parser,
	TitleMessageSender titleMessages,
	CallbackDispatcher callbacks,
	MessageDispatcher messages)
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
					messages.DispatchAsync(new MessageContext(botClient, message), cancellationToken),
				{ ChannelPost : {} message } => 
					messages.DispatchAsync(new MessageContext(botClient, message), cancellationToken),
				
				{ CallbackQuery: { Data: {} data, Message.Chat: {} chat, Id : {} callbackQueryId}} => 
					callbacks.DispatchAsync(
						new CallbackContext(botClient, chat.Id, chat.Title ?? chat.Username!, callbackQueryId),
						data,
						cancellationToken),
				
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
		
		var channelName = originChat.Title ?? originChat.Username!;
		var parsed = await parser.ParseAsync(channelName, text ?? "", ct);
		string? parsedTitle = null;
		List<string> parsedAlternativeNames = [];
		if (parsed is not null)
		{
			var names = parsed.Names.Select(n => parsed.Season > 1 ? $"{n}, {parsed.Season} сезон" : n).ToList();
			parsedTitle = names[0];
			parsedAlternativeNames = parsed.Names.Count > 1 ? names[1..] : [];
		}
		else
		{
			await botClient.SendMessage(message.Chat.Id, "no usable content detected by llm parser", cancellationToken: ct);
		}
		
		var model = new ReleaseFromTelegram()
		{
			Title = parsedTitle ?? GetTitle(message, link),
			SeasonNumber = parsed?.Season ?? 1,
			AlternativeNames = parsedAlternativeNames,
			PostLink = link,
			ChannelId = originChat.Username!,
			ChannelName = channelName,
			Tags = parsed?.Tags.ToList() ??
				(text is null ? [] : 
				GetMessageEntities(message)
				.Where(e => e.Type == MessageEntityType.Hashtag)
				.Select(e => GetEntityText(text, e))
				.ToList()),
			Links = text is null ? [] :
				GetMessageEntities(message)
				.Where(e => e.Type == MessageEntityType.TextLink )
				.Select(e => e.Url ?? "")
				.ToList(),
			ForwardedDate = message.Date,
			OriginalDate = message.ForwardDate ?? message.Date,
		};
		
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
						null,// model.AlternativeNames,
						model.Tags,
						null,
						null,
						new List<CreateTitleSourceDto>
						{
							new(
								model.PostLink,
								model.ChannelName,
								model.ChannelId,
								parsed?.Season ?? 1,
								parsed?.Year,
								model.OriginalDate,
								(List<string>)parsed?.Names! ?? [],
								model.Links,
								model.Tags)		
						}
					)
				);

				// report created title
				var title = await api.GetTitle(titleResult.Id);
				await titleMessages.SendAsync(botClient, message.Chat.Id, title, ct);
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