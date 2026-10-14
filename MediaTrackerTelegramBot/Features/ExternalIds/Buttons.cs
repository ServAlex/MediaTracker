using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.ExternalIds;

[ButtonTag("aei")]
public record ApproveExternalIdsData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new ApproveExternalIdsData(id, at) : null;
}

[ButtonTag("sei")]
public record SetExternalIdData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new SetExternalIdData(id, at) : null;
}

/// <summary>One of the entries resolution considered, picked under the "Set External ID" prompt.</summary>
[ButtonTag("pei")]
public record PickExternalIdData(Guid Id, int AniListId, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(Id), AniListId.ToString(), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 3) is [var id, var aniList, .. var origin]
		&& ShortId.Read(id) is { } titleId
		&& int.TryParse(aniList, out var aniListId)
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new PickExternalIdData(titleId, aniListId, from)
			: null;
}
