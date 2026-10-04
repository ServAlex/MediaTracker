using MediaTracker.Ai.ReleaseParsing;
using MediaTrackerContracts;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Enums;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Forwarded;

/// <summary>
/// A forwarded release post, registered in every chat: joined to the title it belongs to, or as a
/// new one. A chat whose role is a status also sets that status; a default chat shows what was parsed.
/// </summary>
public sealed class ForwardedReleaseHandler(
	BotContext dbContext,
	ICoreApi api,
	IReleaseParser parser,
	ReleaseRegistrar registrar,
	ReplyMarkupFactory markup)
{
	public async Task HandleAsync(
		ITelegramBotClient botClient,
		Message message,
		Chat originChat,
		int messageId,
		CancellationToken ct)
	{
		var text = message.Text ?? message.Caption;
		var parsed = await parser.ParseAsync(ReleaseSource.ChannelName(originChat), text ?? "", ct);

		// Without names there is nothing to match or name a title by.
		if (parsed is null || parsed.Names.Count == 0)
		{
			await botClient.SendMessage(message.Chat.Id, "no usable content detected by llm parser", cancellationToken: ct);
			return;
		}

		var source = ReleaseSource.From(message, originChat, messageId, parsed);
		var role = dbContext.ChatConfigs.FirstOrDefault(c => c.ChatId == message.Chat.Id)?.Role ?? ChatRole.Default;
		var status = role.StatusToSet();

		var matches = await api.FindSameRelease(parsed.Names, source.ParsedSeason);

		if (matches.Count > 1)
		{
			var titles = matches.OrderBy(m => m.Shown(), Alphabetical.Comparer).ToList();
			var lines = titles.Select((t, i) => $"{i + 1}. <b>{Escape(t.Shown())}</b> (<b>{t.Status}</b>)");

			List<List<(string, ReplyData)>> rows =
			[
				.. titles.Select((t, i) => new List<(string, ReplyData)>
				{
					($"{i + 1}. This one", new RegisterReleaseData(t.Id, status, source)),
					($"{i + 1}. Details", new TitleDetailsData(t.Id))
				}),
				[("None of these: a new title", new RegisterReleaseData(null, status, source))]
			];

			await botClient.SendMessage(
				message.Chat.Id,
				$"Matches several titles. Which one is this post for?\n\n{string.Join("\n", lines)}",
				parseMode: ParseMode.Html,
				replyMarkup: await markup.KeyboardAsync(rows),
				cancellationToken: ct);
			return;
		}

		await registrar.RegisterAsync(botClient, message.Chat.Id, matches.FirstOrDefault()?.Id, source, status, ct);
	}
}
