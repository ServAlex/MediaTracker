using System.Diagnostics.Tracing;
using MediaTrackerTelegramBot.Models;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public class TelegramWorkerUpdateHandler(ILogger<TelegramWorkerUpdateHandler> logger)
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
				{ Message : {} message } => 
					HandleMessageAsync(botClient, message, cancellationToken),
				_ => 
					HandleRestAsync(botClient, update, cancellationToken)
			});
		}
		catch (Exception e)
		{
			logger.LogError(e, "failed to handle tg update");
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
		
		// todo:
		// send to api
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
		
		var title = GetEntityText(text, firstHashtag)[1..].Replace('_', ' ');

		return title;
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
	

	private async Task HandleRestAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
	{
		throw new NotImplementedException();
	}

	private async Task HandleMessageAsync(
		ITelegramBotClient botClient, 
		Message message, 
		CancellationToken cancellationToken)
	{
	}

	public async Task HandleErrorAsync(
		ITelegramBotClient botClient, 
		Exception exception, 
		CancellationToken cancellationToken)
	{
		throw new NotImplementedException();
	}
}