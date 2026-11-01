using MediaTracker.Ai.ReleaseParsing;
using MediaTrackerContracts;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Enums;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging;
using MediaTrackerTelegramBot.Messaging.Buttons;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;
using MediaTrackerTelegramBot.Features.Titles.Details;

namespace MediaTrackerTelegramBot.Features.Releases;

/// <summary>
/// A forwarded release post, registered in every chat: joined to the title it belongs to, or as a
/// new one, under a stand-in name when the model found none. A chat whose role is a status also sets
/// that status; a default chat shows what was parsed.
/// </summary>
public sealed class ForwardedReleaseHandler(
	BotContext dbContext,
	ICoreApi api,
	IReleaseParser parser,
	ReleaseRegistrar registrar,
	Keyboards keyboards)
{
	public async Task HandleAsync(
		ITelegramBotClient botClient,
		Message message,
		Chat originChat,
		int? messageId,
		CancellationToken ct)
	{
		var text = message.Text ?? message.Caption;
		var parsed = await parser.ParseAsync(ReleaseSource.ChannelName(originChat), text ?? "", ct);

		var source = ReleaseSource.From(message, originChat, messageId, parsed);
		// No season number names a later part, so its title says which one it is.
		var name = parsed?.Part is { } part
			? $"{ReleaseSource.Name(message, source)}, частина {part}"
			: ReleaseSource.Name(message, source);
		var role = dbContext.ChatConfigs.FirstOrDefault(c => c.ChatId == message.Chat.Id)?.Role ?? ChatRole.Default;
		var status = role.StatusToSet();

		// Registered all the same, under a stand-in name, so it can be found and given its id by hand.
		List<string> notes = [];
		if (source.Names.Count == 0)
			notes.Add("<i>The parser found no names; named after the post's first hashtag, or its link.</i>");
		if (messageId is null)
			notes.Add("<i>Forwarded from a group, which gives no post link; linked to the group.</i>");
		var note = notes.Count > 0 ? string.Join("\n", notes) : null;

		var matches = await api.FindSameRelease(source.Names.Count > 0 ? source.Names : [name], source.ParsedSeason);

		// A later part shares its names and printed season with an earlier part or season, so it is
		// never joined to one unasked.
		if (matches.Count > 1 || (matches.Count == 1 && parsed?.Part is not null))
		{
			var titles = matches.OrderBy(m => m.DisplayName, Alphabetical.Comparer).ToList();
			var lines = titles.Select((t, i) => $"{i + 1}. <b>{Escape(t.DisplayName)}</b> (<b>{t.Status}</b>)");

			List<List<(string, ReplyData)>> rows =
			[
				.. titles.Select((t, i) => new List<(string, ReplyData)>
				{
					($"{i + 1}. This one", new RegisterReleaseData(t.Id, status, name, source)),
					($"{i + 1}. Details", new TitleDetailsData(t.Id))
				}),
				[("None of these: a new title", new RegisterReleaseData(null, status, name, source))]
			];

			await botClient.SendMessage(
				message.Chat.Id,
				(matches.Count > 1
					? "Matches several titles. Which one is this post for?"
					: $"A part ({Escape(name)}) matches a title. Is this post for it?") +
				$"\n\n{string.Join("\n", lines)}",
				parseMode: ParseMode.Html,
				replyMarkup: await keyboards.KeyboardAsync(rows),
				cancellationToken: ct);
			return;
		}

		await registrar.RegisterAsync(botClient, message.Chat.Id, matches.FirstOrDefault()?.Id, name, source, status, ct, note);
	}
}
