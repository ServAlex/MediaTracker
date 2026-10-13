using System.Text.RegularExpressions;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>Asks for the entry by an AniList, MyAnimeList or AniDB link; <see cref="Messages.SetExternalIdReplyHandler"/> takes the reply.</summary>
public sealed partial class SetExternalIdPromptHandler(ICoreApi api) : CallbackHandler<SetExternalIdData>
{
	protected override async Task HandleAsync(SetExternalIdData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var search = SearchName(title);

		await context.Bot.SendMessage(
			context.ChatId,
			// The details the button was pressed on are where the answer goes.
			$"{ReplyPrompt.SetExternalId.Heading([data.Id], new DetailsOrigin(context.MessageId, data.In))}\n" +
			$"<b>{Escape(title.DisplayName)}</b>\n" +
			"\n" +
			"Reply to this message with an AniList, MyAnimeList or AniDB link, or an AniList id, to set it\n" +
			$"<a href=\"https://anilist.co/search/anime?search={Uri.EscapeDataString(search)}\">Search AniList for “{Escape(search)}”</a>",
			parseMode: ParseMode.Html,
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			replyMarkup: new ForceReplyMarkup { InputFieldPlaceholder = "AniList, MAL or AniDB link" },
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
