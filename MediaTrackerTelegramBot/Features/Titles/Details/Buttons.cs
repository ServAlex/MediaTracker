using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Titles.Details;

[ButtonTag("td")]
public record TitleDetailsData(Guid Id) : TitleIdReplyData<TitleDetailsData>(Id);

/// <summary>A list's numbered button: that title's details, as a new message under the list.</summary>
[ButtonTag("tdl")]
public record TitleDetailsFromListData(ListPosition In) : ReplyData
{
	public override string[] Values => In.Values;

	public static ReplyData? Parse(string rest) =>
		ListPosition.Parse(rest) is { } position ? new TitleDetailsFromListData(position) : null;
}

/// <summary>Steps title details through the list they were opened from, redrawing the message.</summary>
[ButtonTag("tdp")]
public record TitleDetailsPageData(ListPosition In) : ReplyData
{
	public override string[] Values => In.Values;

	public static ReplyData? Parse(string rest) =>
		ListPosition.Parse(rest) is { } position ? new TitleDetailsPageData(position) : null;
}
