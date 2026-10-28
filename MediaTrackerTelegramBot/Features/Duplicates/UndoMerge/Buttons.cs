using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Duplicates.UndoMerge;

/// <summary>A message with a button per title merged into this one, each taking it back out.</summary>
[ButtonTag("umm")]
public record UndoMergeMenuData(Guid Id, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(Id), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var id, .. var origin]
		&& ShortId.Read(id) is { } titleId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new UndoMergeMenuData(titleId, from)
			: null;
}

/// <summary>Carries the merge record and the title it went into, which the undo redraws.</summary>
[ButtonTag("ump")]
public record UndoMergeData(Guid RecordId, Guid TitleId, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(RecordId), ShortId.Write(TitleId), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 3) is [var record, var title, .. var origin]
		&& ShortId.Read(record) is { } recordId
		&& ShortId.Read(title) is { } titleId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new UndoMergeData(recordId, titleId, from)
			: null;
}
