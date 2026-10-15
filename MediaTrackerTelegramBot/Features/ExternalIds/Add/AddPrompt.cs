using MediaTrackerContracts.Titles;
using Telegram.Bot.Types;
using MediaTrackerTelegramBot.Features.Titles.Lists;
using MediaTrackerTelegramBot.Messaging.Buttons;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.ExternalIds.Add;

/// <summary>
/// What /add answers short of a title: how to use it, that nothing was found, or the entries a
/// name could mean, which <see cref="PickEntryHandler"/> and <see cref="AddReplyHandler"/> take.
/// </summary>
public static class AddPrompt
{
	/// <summary>Opens the entries to pick from; a reply to a message opening so answers it.</summary>
	public const string Opening = "Add a title:";

	private static readonly LinkPreviewOptions NoPreview = new() { IsDisabled = true };

	public static TitleListMessage Usage { get; } = new(
		"Send /add with a name to search AniList for, or with an AniList, MyAnimeList or AniDB link\n" +
		Searches(null),
		null,
		NoPreview);

	public static TitleListMessage NoEntry(ExternalIdSource source) =>
		new($"AniList has no entry for that {source} link", null, NoPreview);

	public static TitleListMessage NothingFound(string query) =>
		new($"AniList found nothing for <b>{Escape(query)}</b>\n{Searches(query)}\n\nSend /add with a link to one", null, NoPreview);

	public static async Task<TitleListMessage> MessageAsync(string query, IReadOnlyList<AniListEntryDto> found, Keyboards keyboards) =>
		new(
			$"{Opening}\n" +
			$"<b>{Escape(query)}</b>\n" +
			"\n" +
			"Pick one, or reply to this message with an AniList, MyAnimeList or AniDB link, or another name to search for\n" +
			$"<a href=\"{Escape(ExternalIdLinks.AniListSearch(query))}\">Search AniList for “{Escape(query)}”</a>\n" +
			"\n" +
			string.Join("\n", found.Select((e, i) => $"{i + 1}. {ExternalIdLinks.AniList(e.AniListId)}")),
			await keyboards.KeyboardAsync([
				.. found.Select((e, i) => new List<(string, ReplyData)> { (Label(e, i), new PickEntryData(e.AniListId)) })
			]),
			NoPreview);

	/// <summary>Whether the message is a reply to the entries to pick from.</summary>
	public static bool IsAnswer(Message message) =>
		message.ReplyToMessage is { Text: { } prompt } && prompt.StartsWith(Opening, StringComparison.Ordinal);

	private static string Label(AniListEntryDto entry, int index) =>
		$"{index + 1}. {entry.Year?.ToString() ?? "?"}. {entry.Format ?? "?"}. {entry.Name}" +
		(entry.TrackedBy is null ? "" : " (tracked)");

	private static string Searches(string? query)
	{
		var suffix = string.IsNullOrEmpty(query) ? "" : $" for “{Escape(query)}”";
		return string.Join("\n",
			$"<a href=\"{Escape(ExternalIdLinks.AniListSearch(query))}\">Search AniList{suffix}</a>",
			$"<a href=\"{Escape(ExternalIdLinks.AniDbSearch(query))}\">Search AniDB{suffix}</a>",
			$"<a href=\"{Escape(ExternalIdLinks.MyAnimeListSearch(query))}\">Search MyAnimeList{suffix}</a>");
	}
}
