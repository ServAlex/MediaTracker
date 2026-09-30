using MediaTracker.Ai.ReleaseParsing;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Enums;
using MediaTrackerTelegramBot.Models;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Forwarded;

/// <summary>
/// A forwarded release post. What happens to it depends on the chat's role: a chat with a
/// role registers the title, a default one only reports what is known about it.
/// </summary>
public sealed class ForwardedReleaseHandler(
	BotContext dbContext,
	ICoreApi api,
	IReleaseParser parser,
	TitleMessageSender titleMessages)
{
	public async Task HandleAsync(
		ITelegramBotClient botClient,
		Message message,
		Chat originChat,
		int messageId,
		CancellationToken ct)
	{
		var text = message.Text ?? message.Caption;
		var parsed = await parser.ParseAsync(ReleaseFromTelegramFactory.ChannelName(originChat), text ?? "", ct);

		if (parsed is null || parsed.Names.Count == 0)
		{
			await botClient.SendMessage(message.Chat.Id, "no usable content detected by llm parser", cancellationToken: ct);
		}

		var model = ReleaseFromTelegramFactory.Create(message, originChat, messageId, parsed);

		var chatRecord = dbContext.ChatConfigs.FirstOrDefault(c => c.ChatId == message.Chat.Id);
		if (chatRecord is not null && chatRecord.Role != ChatRole.Default)
		{
			await RegisterAsync(botClient, message, text, model, parsed, ct);
		}
		else
		{
			await ReportAsync(botClient, message, model, ct);
		}
	}

	private async Task RegisterAsync(
		ITelegramBotClient botClient,
		Message message,
		string? text,
		ReleaseFromTelegram model,
		ParsedRelease? parsed,
		CancellationToken ct)
	{
		// todo: make more thorough check
		var titles = await api.GetTitles(query: model.Title);
		if (titles.Count > 0)
		{
			await botClient.SendMessage(message.Chat.Id, "title already exists", cancellationToken: ct);
			return;
		}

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
						parsed?.Names.ToList() ?? [],
						model.Links,
						model.Tags,
						text)
				}
			)
		);

		var title = await api.GetTitle(titleResult.Id);
		await titleMessages.SendAsync(botClient, message.Chat.Id, title, ct);
	}

	private async Task ReportAsync(
		ITelegramBotClient botClient,
		Message message,
		ReleaseFromTelegram model,
		CancellationToken ct)
	{
		var titles = await api.GetTitles(query: model.Title);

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
