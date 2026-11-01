using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Titles.StatusReview;

/// <summary>Starts reviewing the titles of one status, as a new message.</summary>
[ButtonTag("srs")]
public record StatusReviewStartData(TitleStatus Of) : ReplyData
{
	public override string[] Values => [Of.ToString()];

	public static ReplyData? Parse(string rest) =>
		Value.Enum<TitleStatus>(rest) is { } status ? new StatusReviewStartData(status) : null;
}

/// <summary>Steps the review to another position of the titles with that status.</summary>
[ButtonTag("srp")]
public record StatusReviewPageData(int At, TitleStatus Of) : ReplyData
{
	public override string[] Values => [At.ToString(), Of.ToString()];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':') is [var at, var of]
		&& int.TryParse(at, out var position) && position >= 0
		&& Value.Enum<TitleStatus>(of) is { } status
			? new StatusReviewPageData(position, status)
			: null;
}

/// <summary>Gives the title shown at <paramref name="At"/> the status <paramref name="To"/>, then shows the next.</summary>
[ButtonTag("srt")]
public record StatusReviewSetData(Guid Id, TitleStatus To, int At, TitleStatus Of) : ReplyData
{
	public override string[] Values => [ShortId.Write(Id), To.ToString(), At.ToString(), Of.ToString()];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':') is [var id, var to, var at, var of]
		&& (ShortId.Read(id), Value.Enum<TitleStatus>(to), Value.Enum<TitleStatus>(of)) is ({ } titleId, { } target, { } status)
		&& int.TryParse(at, out var position) && position >= 0
			? new StatusReviewSetData(titleId, target, position, status)
			: null;
}
