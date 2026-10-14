using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Duplicates;

/// <summary>Duplicate candidates as a new review message, under what it was opened from: stepping is <see cref="DuplicatePageData"/>.</summary>
[ButtonTag("drs")]
public record DuplicateReviewStartData(ReviewScope Scope) : ReplyData
{
	public override string[] Values => Scope.Values;

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var titleId, var query] && ReviewScope.Parse(titleId, query) is { } scope
			? new DuplicateReviewStartData(scope)
			: null;
}

/// <summary>
/// Which list of duplicate candidates a review message steps through: pairs involving one
/// title, pairs where a title matches a search, or all of them.
/// </summary>
public record ReviewScope(Guid? TitleId, string? Query)
{
	public static readonly ReviewScope All = new(null, null);

	/// <summary>Written last by every variant that carries it, so the search text needs no escaping.</summary>
	public string[] Values => [TitleId is { } id ? ShortId.Write(id) : "", Query ?? ""];

	public static ReviewScope? Parse(string titleId, string query) =>
		titleId.Length == 0
			? new ReviewScope(null, query.Length == 0 ? null : query)
			: ShortId.Read(titleId) is { } id ? new ReviewScope(id, query.Length == 0 ? null : query) : null;
}

/// <summary>The duplicate candidate at one position of a review list.</summary>
[ButtonTag("dp")]
public record DuplicatePageData(int At, ReviewScope Scope) : ReplyData
{
	public override string[] Values => [At.ToString(), .. Scope.Values];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 3) is [var at, var titleId, var query]
		&& int.TryParse(at, out var position) && position >= 0
		&& ReviewScope.Parse(titleId, query) is { } scope
			? new DuplicatePageData(position, scope)
			: null;
}

/// <summary>
/// Merges the pair the message showed. The survivor is named by its side as Core stores the pair
/// — a second title id would not fit in 64 bytes.
/// </summary>
/// <param name="At">Where the message was, to show what is there once the pair is gone.</param>
[ButtonTag("dm")]
public record DuplicateMergeData(Guid CandidateId, bool KeepTitleA, int At, ReviewScope Scope) : ReplyData
{
	public override string[] Values =>
		[ShortId.Write(CandidateId), KeepTitleA ? "a" : "b", At.ToString(), .. Scope.Values];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 5) is [var candidate, var side and ("a" or "b"), var at, var titleId, var query]
		&& ShortId.Read(candidate) is { } candidateId
		&& int.TryParse(at, out var position) && position >= 0
		&& ReviewScope.Parse(titleId, query) is { } scope
			? new DuplicateMergeData(candidateId, side == "a", position, scope)
			: null;
}

/// <summary>Records that the pair the message showed is two titles.</summary>
[ButtonTag("dn")]
public record NotDuplicateData(Guid CandidateId, int At, ReviewScope Scope) : ReplyData
{
	public override string[] Values => [ShortId.Write(CandidateId), At.ToString(), .. Scope.Values];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 4) is [var candidate, var at, var titleId, var query]
		&& ShortId.Read(candidate) is { } candidateId
		&& int.TryParse(at, out var position) && position >= 0
		&& ReviewScope.Parse(titleId, query) is { } scope
			? new NotDuplicateData(candidateId, position, scope)
			: null;
}

/// <summary>Records that the pair is two titles, then asks for a tag for both: one franchise.</summary>
[ButtonTag("dnt")]
public record NotDuplicateAddTagData(Guid CandidateId, int At, ReviewScope Scope) : ReplyData
{
	public override string[] Values => [ShortId.Write(CandidateId), At.ToString(), .. Scope.Values];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 4) is [var candidate, var at, var titleId, var query]
		&& ShortId.Read(candidate) is { } candidateId
		&& int.TryParse(at, out var position) && position >= 0
		&& ReviewScope.Parse(titleId, query) is { } scope
			? new NotDuplicateAddTagData(candidateId, position, scope)
			: null;
}
