using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Duplicates.Verdicts;

/// <summary>A title's "not a duplicate" verdicts as a new message: stepping is <see cref="VerdictPageData"/>.</summary>
[ButtonTag("vrs")]
public record VerdictReviewStartData(Guid TitleId) : ReplyData
{
	public override string[] Values => [ShortId.Write(TitleId)];

	public static ReplyData? Parse(string rest) =>
		ShortId.Read(rest) is { } titleId ? new VerdictReviewStartData(titleId) : null;
}

/// <summary>The "not a duplicate" verdict at one position of a title's verdict list.</summary>
[ButtonTag("vp")]
public record VerdictPageData(int At, Guid TitleId) : ReplyData
{
	public override string[] Values => [At.ToString(), ShortId.Write(TitleId)];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':') is [var at, var title]
		&& int.TryParse(at, out var position) && position >= 0
		&& ShortId.Read(title) is { } titleId
			? new VerdictPageData(position, titleId)
			: null;
}

/// <summary>Undoes the verdict the message showed.</summary>
[ButtonTag("vi")]
public record InvalidateVerdictData(Guid VerdictId, int At, Guid TitleId) : ReplyData
{
	public override string[] Values => [ShortId.Write(VerdictId), At.ToString(), ShortId.Write(TitleId)];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':') is [var verdict, var at, var title]
		&& ShortId.Read(verdict) is { } verdictId
		&& int.TryParse(at, out var position) && position >= 0
		&& ShortId.Read(title) is { } titleId
			? new InvalidateVerdictData(verdictId, position, titleId)
			: null;
}
