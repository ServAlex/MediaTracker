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
		var source = new CreateTitleSourceDto(
			model.PostLink,
			model.ChannelName,
			model.ChannelId,
			parsed?.Season ?? 1,
			parsed?.Year,
			model.OriginalDate,
			parsed?.Names.ToList() ?? [],
			model.Links,
			model.Tags,
			text);

		var matches = await SameReleaseAsync(parsed?.Names.Count > 0 ? parsed.Names : [model.Title], source.ParsedSeason);

		if (matches.Count > 1)
		{
			await botClient.SendMessage(
				message.Chat.Id,
				$"matches several titles, not registered:\n{string.Join("\n", matches.Select(m => m.Title.Name))}",
				cancellationToken: ct);
			return;
		}

		Guid titleId;
		if (matches is [var (existing, sources)])
		{
			if (sources.Any(s => s.ChannelId == model.ChannelId))
			{
				await botClient.SendMessage(message.Chat.Id, "title already exists", cancellationToken: ct);
				return;
			}

			await api.CreateSource(existing.Id, source);
			await botClient.SendMessage(message.Chat.Id, "added as a source to an existing title", cancellationToken: ct);
			titleId = existing.Id;
		}
		else
		{
			var created = await api.CreateTitle(
				new CreateTitleDto(model.Title, TitleStatus.NotDecided, null, model.Tags, null, null, [source]));
			titleId = created.Id;
		}

		var title = await api.GetTitle(titleId);
		await titleMessages.SendAsync(botClient, message.Chat.Id, title, ct);
	}

	/// <summary>
	/// Titles that already carry one of these names and the same season. Coarse: an exact name
	/// match only, so differently translated names still end up as separate titles.
	/// </summary>
	private async Task<List<(TitleDto Title, List<TitleSourceDto> Sources)>> SameReleaseAsync(
		IReadOnlyList<string> names,
		int season)
	{
		var candidates = new Dictionary<Guid, TitleDto>();
		foreach (var name in names)
		foreach (var title in await api.GetTitles(query: name))
			if (title.AggregatedNames.Contains(name, StringComparer.OrdinalIgnoreCase))
				candidates.TryAdd(title.Id, title);

		var matches = new List<(TitleDto, List<TitleSourceDto>)>();
		foreach (var title in candidates.Values)
		{
			var sources = await api.GetSourcesForTitle(title.Id);

			// Names never carry a season, so a sequel shares its names with the first season.
			if (sources.Select(s => s.ParsedSeason).DefaultIfEmpty(1).Max() == season)
				matches.Add((title, sources));
		}

		return matches;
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
