using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Titles.Tags;

[ButtonTag("tat")]
public record AddTagData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new AddTagData(id, at) : null;
}

/// <summary>A message with a button per tag of the title, each removing it.</summary>
[ButtonTag("rtm")]
public record RemoveTagMenuData(Guid Id, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(Id), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var id, .. var origin]
		&& ShortId.Read(id) is { } titleId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new RemoveTagMenuData(titleId, from)
			: null;
}

[ButtonTag("rt")]
public record RemoveTagData(Guid Id, string Hashtag, DetailsOrigin? Origin = null) : ReplyData
{
	// The tag and the origin both may hold the separator, so the tag goes with its length.
	public override string[] Values => [ShortId.Write(Id), Hashtag.Length.ToString(), Hashtag, .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest)
	{
		if (rest.Split(':', 3) is not [var id, var length, var tail]) return null;
		if (ShortId.Read(id) is not { } titleId) return null;
		if (!int.TryParse(length, out var n) || n <= 0 || n > tail.Length) return null;

		var after = tail[n..];
		if (after.Length > 0 && after[0] != ':') return null;

		return DetailsOrigin.ParseOptional(after.Length == 0 ? null : after[1..]) is (true, var from)
			? new RemoveTagData(titleId, tail[..n], from)
			: null;
	}
}
