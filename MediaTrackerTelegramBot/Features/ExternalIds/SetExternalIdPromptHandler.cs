using System.Text.RegularExpressions;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using MediaTrackerTelegramBot.Messaging.Commands;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.ExternalIds;

/// <summary>
/// Asks for the entry by an AniList, MyAnimeList or AniDB link; <see cref="Messages.SetExternalIdReplyHandler"/> takes the reply.
/// The entries resolution considered are offered as buttons, <see cref="PickExternalIdHandler"/> taking the press.
/// </summary>
public sealed partial class SetExternalIdPromptHandler(ICoreApi api, ReplyMarkupFactory markup) : CallbackHandler<SetExternalIdData>
{
	protected override async Task HandleAsync(SetExternalIdData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var candidates = await api.GetExternalIdCandidates(data.Id);
		var search = SearchName(title);
		// The details the button was pressed on are where the answer goes.
		var origin = new DetailsOrigin(context.MessageId, data.In);

		var text =
			$"{ReplyPrompt.SetExternalId.Heading([data.Id], origin)}\n" +
			$"<b>{Escape(title.DisplayName)}</b>\n" +
			"\n" +
			(candidates.Count > 0 ? "Pick one, or reply" : "Reply") +
			" to this message with an AniList, MyAnimeList or AniDB link, or an AniList id, to set it\n" +
			$"<a href=\"https://anilist.co/search/anime?search={Uri.EscapeDataString(search)}\">Search AniList for “{Escape(search)}”</a>";

		// A message carries buttons or a forced reply, not both; a reply to it is still taken.
		ReplyMarkup replyMarkup = candidates.Count == 0
			? new ForceReplyMarkup { InputFieldPlaceholder = "AniList, MAL or AniDB link" }
			: await markup.KeyboardAsync([
				.. candidates.Select((c, i) => new List<(string, ReplyData)>
					{ ($"{i + 1}. {c.Year?.ToString() ?? "?"}. {c.Score}. {c.Name}", new PickExternalIdData(data.Id, c.AniListId, origin)) })
			]);

		if (candidates.Count > 0)
			text += "\n\n" + string.Join("\n", candidates.Select((c, i) => $"{i + 1}. {ExternalIdLinks.AniList(c.AniListId)}"));

		await context.Bot.SendMessage(
			context.ChatId,
			text,
			parseMode: ParseMode.Html,
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			replyMarkup: replyMarkup,
			cancellationToken: ct);
	}

	/// <summary>
	/// The longest name with no Cyrillic in it: AniList holds no Ukrainian names, and the longest
	/// romaji or English name narrows its search best. The display name when there is none.
	/// </summary>
	private static string SearchName(TitleDto title) =>
		title.AggregatedNames
			.Where(name => !Cyrillic().IsMatch(name))
			.MaxBy(name => name.Length)
		?? title.Name;

	[GeneratedRegex(@"\p{IsCyrillic}")]
	private static partial Regex Cyrillic();
}
