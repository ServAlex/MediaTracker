using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Titles.Status;

/// <summary>The card's "Set status": no details to come back to.</summary>
[ButtonTag("tssm")]
public record TitleSetStatusShowMenuData(Guid Id) : TitleIdReplyData<TitleSetStatusShowMenuData>(Id);

/// <summary>Title details' "Set status": the status picked redraws them.</summary>
[ButtonTag("dssm")]
public record DetailsSetStatusMenuData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new DetailsSetStatusMenuData(id, at) : null;
}

[ButtonTag("tss")]
public record TitleSetStatusData(Guid Id, TitleStatus S, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(Id), S.ToString(), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 3) is [var id, var status, .. var origin]
		&& (ShortId.Read(id), Value.Enum<TitleStatus>(status)) is ({ } titleId, { } parsed)
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new TitleSetStatusData(titleId, parsed, from)
			: null;
}
