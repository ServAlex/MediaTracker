using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Titles.Details;

/// <summary>
/// Under a reply to something that changed titles, the way to see them now: "Show details" for
/// one, numbered to match the reply's list for several.
/// </summary>
public static class TitleDetailsButtons
{
	public static List<(string Text, ReplyData Data)> Row(params IReadOnlyList<Guid> titleIds) =>
		titleIds is [var only]
			? [("Show details", new TitleDetailsData(only))]
			: [.. titleIds.Select((id, i) => ($"{i + 1} details", (ReplyData)new TitleDetailsData(id)))];
}
