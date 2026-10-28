using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

/// <summary>Searches for titles carrying a tag. The tag is free text, so it is the only value.</summary>
// Not "Tag": that is ReplyData's own, the variant's name in callback data.
[ButtonTag("tgs")]
public record TagSearchData(string Hashtag) : ReplyData
{
	public override string[] Values => [Hashtag];

	public static ReplyData? Parse(string rest) => rest.Length == 0 ? null : new TagSearchData(rest);
}

[ButtonTag("ls")]
public record ListTitlesWithStatusData(TitleStatus S) : ReplyData
{
	public override string[] Values => [S.ToString()];

	public static ReplyData? Parse(string rest) =>
		Value.Enum<TitleStatus>(rest) is { } status ? new ListTitlesWithStatusData(status) : null;
}

/// <summary>A page of the title list. The filter is the same pair GetTitles takes.</summary>
[ButtonTag("tlp")]
public record TitleListPageData(int Page, string? Query, TitleStatus? Status) : ReplyData
{
	// Query is the only value anywhere holding text a user typed, so it goes last and the
	// split stops before it: it may contain the separator and needs no escaping.
	public override string[] Values => [Page.ToString(), Status?.ToString() ?? "", Query ?? ""];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 3) is [var page, var status, var query]
		&& int.TryParse(page, out var number)
		&& Value.OptionalEnum<TitleStatus>(status) is (true, var parsed)
			? new TitleListPageData(number, query.Length == 0 ? null : query, parsed)
			: null;
}

/// <summary>A page of the titles with several sources.</summary>
[ButtonTag("tlpm")]
public record TitleListSeveralSourcesPageData(int Page) : ReplyData
{
	public override string[] Values => [Page.ToString()];

	public static ReplyData? Parse(string rest) =>
		int.TryParse(rest, out var page) ? new TitleListSeveralSourcesPageData(page) : null;
}

/// <summary>The titles whose AniList id is in one state, as a new message: paging is <see cref="TitleListByExternalIdPageData"/>.</summary>
[ButtonTag("lxs")]
public record ExternalIdListData(ResolutionState State) : ReplyData
{
	public override string[] Values => [State.ToString()];

	public static ReplyData? Parse(string rest) =>
		Value.Enum<ResolutionState>(rest) is { } state ? new ExternalIdListData(state) : null;
}

/// <summary>A page of the titles whose AniList id is in one state.</summary>
[ButtonTag("tlpx")]
public record TitleListByExternalIdPageData(int Page, ResolutionState State) : ReplyData
{
	public override string[] Values => [Page.ToString(), State.ToString()];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':') is [var page, var state]
		&& int.TryParse(page, out var number)
		&& Value.Enum<ResolutionState>(state) is { } parsed
			? new TitleListByExternalIdPageData(number, parsed)
			: null;
}
