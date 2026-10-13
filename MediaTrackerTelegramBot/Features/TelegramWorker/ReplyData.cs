using System.Linq.Expressions;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerTelegramBot.DB.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// What a button carries. Each variant writes its own values and reads them back, so the
/// codec never inspects a type. The polymorphic JSON is the other half: it is what goes to
/// <see cref="DB.Entities.CallbackDataCache"/> when a payload will not fit inline, and it
/// is also where the tags come from.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "t")]
[JsonDerivedType(typeof(SetRoleData), typeDiscriminator: "setRole")]
[JsonDerivedType(typeof(TitleDetailsData), typeDiscriminator: "td")]
[JsonDerivedType(typeof(TitleSetStatusShowMenuData), typeDiscriminator: "tssm")]
[JsonDerivedType(typeof(DetailsSetStatusMenuData), typeDiscriminator: "dssm")]
[JsonDerivedType(typeof(TitleSetStatusData), typeDiscriminator: "tss")]
[JsonDerivedType(typeof(ListTitlesWithStatusData), typeDiscriminator: "ls")]
[JsonDerivedType(typeof(TitleRenameData), typeDiscriminator: "tr")]
[JsonDerivedType(typeof(AddTagData), typeDiscriminator: "tat")]
[JsonDerivedType(typeof(TitleExtrasData), typeDiscriminator: "tx")]
[JsonDerivedType(typeof(RemoveTagMenuData), typeDiscriminator: "rtm")]
[JsonDerivedType(typeof(RemoveTagData), typeDiscriminator: "rt")]
[JsonDerivedType(typeof(CloseMessageData), typeDiscriminator: "cls")]
[JsonDerivedType(typeof(ReparseMenuData), typeDiscriminator: "rsm")]
[JsonDerivedType(typeof(ReparseSourceData), typeDiscriminator: "rsp")]
[JsonDerivedType(typeof(TagSearchData), typeDiscriminator: "tgs")]
[JsonDerivedType(typeof(AbsorbPromptData), typeDiscriminator: "abp")]
[JsonDerivedType(typeof(TitleMergeData), typeDiscriminator: "tm")]
[JsonDerivedType(typeof(TitleMergeCancelData), typeDiscriminator: "tmc")]
[JsonDerivedType(typeof(ApproveExternalIdsData), typeDiscriminator: "aei")]
[JsonDerivedType(typeof(SetExternalIdData), typeDiscriminator: "sei")]
[JsonDerivedType(typeof(PickExternalIdData), typeDiscriminator: "pei")]
[JsonDerivedType(typeof(TitleListPageData), typeDiscriminator: "tlp")]
[JsonDerivedType(typeof(TitleListByExternalIdPageData), typeDiscriminator: "tlpx")]
[JsonDerivedType(typeof(ExternalIdListData), typeDiscriminator: "lxs")]
[JsonDerivedType(typeof(DuplicateReviewStartData), typeDiscriminator: "drs")]
[JsonDerivedType(typeof(VerdictReviewStartData), typeDiscriminator: "vrs")]
[JsonDerivedType(typeof(TitleDetailsFromListData), typeDiscriminator: "tdl")]
[JsonDerivedType(typeof(TitleDetailsPageData), typeDiscriminator: "tdp")]
[JsonDerivedType(typeof(PrimarySourceMenuData), typeDiscriminator: "psm")]
[JsonDerivedType(typeof(SetPrimarySourceData), typeDiscriminator: "psp")]
[JsonDerivedType(typeof(DuplicatePageData), typeDiscriminator: "dp")]
[JsonDerivedType(typeof(DuplicateMergeData), typeDiscriminator: "dm")]
[JsonDerivedType(typeof(NotDuplicateData), typeDiscriminator: "dn")]
[JsonDerivedType(typeof(NotDuplicateAddTagData), typeDiscriminator: "dnt")]
[JsonDerivedType(typeof(VerdictPageData), typeDiscriminator: "vp")]
[JsonDerivedType(typeof(InvalidateVerdictData), typeDiscriminator: "vi")]
[JsonDerivedType(typeof(RegisterReleaseData), typeDiscriminator: "rr")]
[JsonDerivedType(typeof(NoopData), typeDiscriminator: "x")]
public abstract record ReplyData
{
	public string Tag => ReplyDataFormat.TagOf(GetType());

	public abstract string[] Values { get; }
}

/// <summary>
/// A button that acts on one title and carries nothing else. Reading it back is the same
/// work every time, so it is written here and the variant only names itself.
/// </summary>
public abstract record TitleIdReplyData<TSelf>(Guid Id) : ReplyData
	where TSelf : TitleIdReplyData<TSelf>
{
	// C# has no constructor constraint with arguments, so the primary constructor is
	// compiled to a delegate once per closed type instead.
	private static readonly Func<Guid, TSelf> New = Compile();

	public override string[] Values => [Id.ToString("N")];

	public static ReplyData? Parse(string rest) => Value.Id(rest) is { } id ? New(id) : null;

	private static Func<Guid, TSelf> Compile()
	{
		var id = Expression.Parameter(typeof(Guid));
		var constructor = typeof(TSelf).GetConstructor([typeof(Guid)])
			?? throw new InvalidOperationException($"{typeof(TSelf).Name} needs a (Guid) constructor");

		return Expression.Lambda<Func<Guid, TSelf>>(Expression.New(constructor, id), id).Compile();
	}
}

public record TitleDetailsData(Guid Id) : TitleIdReplyData<TitleDetailsData>(Id);

public record TitleRenameData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new TitleRenameData(id, at) : null;
}

public record AddTagData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new AddTagData(id, at) : null;
}

public record TitleExtrasData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new TitleExtrasData(id, at) : null;
}

/// <summary>A message with a button per tag of the title, each removing it.</summary>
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

/// <summary>A message with a button per source of the title, each parsing its post again.</summary>
public record ReparseMenuData(Guid Id, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(Id), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var id, .. var origin]
		&& ShortId.Read(id) is { } titleId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new ReparseMenuData(titleId, from)
			: null;
}

/// <summary>Carries the source, not its title, as <see cref="SetPrimarySourceData"/> does.</summary>
public record ReparseSourceData(Guid SourceId, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(SourceId), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var source, .. var origin]
		&& ShortId.Read(source) is { } sourceId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new ReparseSourceData(sourceId, from)
			: null;
}

/// <summary>Deletes the message it is pressed under.</summary>
public record CloseMessageData : ReplyData
{
	public override string[] Values => [];

	public static ReplyData Parse(string rest) => new CloseMessageData();
}

/// <summary>Searches for titles carrying a tag. The tag is free text, so it is the only value.</summary>
// Not "Tag": that is ReplyData's own, the variant's name in callback data.
public record TagSearchData(string Hashtag) : ReplyData
{
	public override string[] Values => [Hashtag];

	public static ReplyData? Parse(string rest) => rest.Length == 0 ? null : new TagSearchData(rest);
}

public record AbsorbPromptData(Guid Id) : TitleIdReplyData<AbsorbPromptData>(Id);

/// <summary>Merges one title into another, both picked by hand rather than proposed by detection.</summary>
/// <param name="PromptId">The "find a duplicate" prompt the pick answered, deleted once this is decided.</param>
public record TitleMergeData(Guid LoserId, Guid WinnerId, int PromptId) : ReplyData
{
	public override string[] Values => [ShortId.Write(LoserId), ShortId.Write(WinnerId), PromptId.ToString()];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':') is [var loser, var winner, var prompt]
		&& (ShortId.Read(loser), ShortId.Read(winner)) is ({ } l, { } w)
		&& int.TryParse(prompt, out var promptId)
			? new TitleMergeData(l, w, promptId)
			: null;
}

/// <summary>Drops a merge confirmation, keeping the way to both titles' details.</summary>
/// <param name="PromptId">As <see cref="TitleMergeData.PromptId"/>.</param>
public record TitleMergeCancelData(Guid FirstId, Guid SecondId, int PromptId) : ReplyData
{
	public override string[] Values => [ShortId.Write(FirstId), ShortId.Write(SecondId), PromptId.ToString()];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':') is [var first, var second, var prompt]
		&& (ShortId.Read(first), ShortId.Read(second)) is ({ } f, { } s)
		&& int.TryParse(prompt, out var promptId)
			? new TitleMergeCancelData(f, s, promptId)
			: null;
}

public record ApproveExternalIdsData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new ApproveExternalIdsData(id, at) : null;
}

public record SetExternalIdData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new SetExternalIdData(id, at) : null;
}

/// <summary>One of the entries resolution considered, picked under the "Set External ID" prompt.</summary>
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

/// <summary>The card's "Set status": no details to come back to.</summary>
public record TitleSetStatusShowMenuData(Guid Id) : TitleIdReplyData<TitleSetStatusShowMenuData>(Id);

/// <summary>Title details' "Set status": the status picked redraws them.</summary>
public record DetailsSetStatusMenuData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new DetailsSetStatusMenuData(id, at) : null;
}

public record PrimarySourceMenuData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new PrimarySourceMenuData(id, at) : null;
}

/// <summary>
/// Title details a menu or prompt was opened from: the message, and its place in a title list,
/// so what is picked there redraws them.
/// </summary>
public record DetailsOrigin(int MessageId, ListPosition? In)
{
	public string[] Values => [MessageId.ToString(), .. In?.Values ?? []];

	public static DetailsOrigin? Parse(string rest) =>
		rest.Split(':', 2) switch
		{
			[var message] when int.TryParse(message, out var id) => new DetailsOrigin(id, null),
			[var message, var position] when int.TryParse(message, out var id) && ListPosition.Parse(position) is { } at =>
				new DetailsOrigin(id, at),
			_ => null
		};

	/// <summary>The origin, when anything follows the values before it.</summary>
	public static (bool Ok, DetailsOrigin? Origin) ParseOptional(string? rest) =>
		rest is null ? (true, null) : Parse(rest) is { } origin ? (true, origin) : (false, null);
}

/// <summary>Carries the source, not its title: Core finds the title from it.</summary>
public record SetPrimarySourceData(Guid SourceId, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(SourceId), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var source, .. var origin]
		&& ShortId.Read(source) is { } sourceId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new SetPrimarySourceData(sourceId, from)
			: null;
}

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

public record SetRoleData(ChatRole Role) : ReplyData
{
	public override string[] Values => [Role.ToString()];

	public static ReplyData? Parse(string rest) =>
		Value.Enum<ChatRole>(rest) is { } role ? new SetRoleData(role) : null;
}

public record ListTitlesWithStatusData(TitleStatus S) : ReplyData
{
	public override string[] Values => [S.ToString()];

	public static ReplyData? Parse(string rest) =>
		Value.Enum<TitleStatus>(rest) is { } status ? new ListTitlesWithStatusData(status) : null;
}

/// <summary>A page of the title list. The filter is the same pair GetTitles takes.</summary>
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

/// <summary>The titles whose AniList id is in one state, as a new message: paging is <see cref="TitleListByExternalIdPageData"/>.</summary>
public record ExternalIdListData(ResolutionState State) : ReplyData
{
	public override string[] Values => [State.ToString()];

	public static ReplyData? Parse(string rest) =>
		Value.Enum<ResolutionState>(rest) is { } state ? new ExternalIdListData(state) : null;
}

/// <summary>Duplicate candidates as a new review message, under what it was opened from: stepping is <see cref="DuplicatePageData"/>.</summary>
public record DuplicateReviewStartData(ReviewScope Scope) : ReplyData
{
	public override string[] Values => Scope.Values;

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var titleId, var query] && ReviewScope.Parse(titleId, query) is { } scope
			? new DuplicateReviewStartData(scope)
			: null;
}

/// <summary>A title's "not a duplicate" verdicts as a new message: stepping is <see cref="VerdictPageData"/>.</summary>
public record VerdictReviewStartData(Guid TitleId) : ReplyData
{
	public override string[] Values => [ShortId.Write(TitleId)];

	public static ReplyData? Parse(string rest) =>
		ShortId.Read(rest) is { } titleId ? new VerdictReviewStartData(titleId) : null;
}

/// <summary>
/// Which title list a title was opened from, and where in it: the same filter a list page carries,
/// and a position rather than a title id, so stepping finds what is there now.
/// </summary>
public record TitleListFilter(string? Query, TitleStatus? Status, ResolutionState? State)
{
	public static TitleListFilter Of(string? query, TitleStatus? status, ResolutionState? state) =>
		new(string.IsNullOrWhiteSpace(query) ? null : query, status, state);

	// The query is free text, so it goes last and needs no escaping.
	public string[] Values => [Status?.ToString() ?? "", State?.ToString() ?? "", Query ?? ""];

	public static TitleListFilter? Parse(string status, string state, string query) =>
		(Value.OptionalEnum<TitleStatus>(status), Value.OptionalEnum<ResolutionState>(state)) is ((true, var s), (true, var r))
			? Of(query, s, r)
			: null;
}

/// <summary>Where in which title list a title was opened, so what acts on it can come back there.</summary>
public record ListPosition(int At, TitleListFilter Filter)
{
	// The filter ends in free text, so a position is always last.
	public string[] Values => [At.ToString(), .. Filter.Values];

	public static ListPosition? Parse(string rest) =>
		rest.Split(':', 4) is [var at, var status, var state, var query]
		&& int.TryParse(at, out var position) && position >= 0
		&& TitleListFilter.Parse(status, state, query) is { } filter
			? new ListPosition(position, filter)
			: null;
}

/// <summary>A list's numbered button: that title's details, as a new message under the list.</summary>
public record TitleDetailsFromListData(ListPosition In) : ReplyData
{
	public override string[] Values => In.Values;

	public static ReplyData? Parse(string rest) =>
		ListPosition.Parse(rest) is { } position ? new TitleDetailsFromListData(position) : null;
}

/// <summary>Steps title details through the list they were opened from, redrawing the message.</summary>
public record TitleDetailsPageData(ListPosition In) : ReplyData
{
	public override string[] Values => In.Values;

	public static ReplyData? Parse(string rest) =>
		ListPosition.Parse(rest) is { } position ? new TitleDetailsPageData(position) : null;
}

/// <summary>
/// A button on title details that acts on the title and then shows it again: where it was in a list,
/// when the details were opened from one.
/// </summary>
public abstract record TitleInListReplyData(Guid Id, ListPosition? In) : ReplyData
{
	public override string[] Values => [ShortId.Write(Id), .. In?.Values ?? []];

	protected static (Guid Id, ListPosition? In)? Read(string rest) =>
		rest.Split(':', 2) switch
		{
			[var id] when ShortId.Read(id) is { } titleId => (titleId, null),
			[var id, var position] when (ShortId.Read(id), ListPosition.Parse(position)) is ({ } titleId, { } at) => (titleId, at),
			_ => null
		};
}

/// <summary>A page of the titles whose AniList id is in one state.</summary>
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

/// <summary>The "not a duplicate" verdict at one position of a title's verdict list.</summary>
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

/// <summary>
/// Puts a forwarded release on the title picked for it, or on a new one called <see cref="Name"/>
/// when <see cref="TitleId"/> is null. Carries the whole release, so it always travels through the
/// callback cache.
/// </summary>
public record RegisterReleaseData(Guid? TitleId, TitleStatus? Status, string Name, CreateTitleSourceDto Source) : ReplyData
{
	private sealed record Release(string Name, CreateTitleSourceDto Source);

	// The name and the release are free text, so they go last, as one value.
	public override string[] Values =>
		[TitleId?.ToString("N") ?? "", Status?.ToString() ?? "", JsonSerializer.Serialize(new Release(Name, Source))];

	public static ReplyData? Parse(string rest)
	{
		if (rest.Split(':', 3) is not [var id, var status, var json]) return null;
		if (Value.OptionalEnum<TitleStatus>(status) is not (true, var parsed)) return null;

		Guid? titleId = id.Length == 0 ? null : Value.Id(id);
		if (id.Length > 0 && titleId is null) return null;

		try
		{
			return JsonSerializer.Deserialize<Release>(json) is { } release
				? new RegisterReleaseData(titleId, parsed, release.Name, release.Source)
				: null;
		}
		catch (JsonException)
		{
			return null;
		}
	}
}

/// <summary>A button that only holds its place in the row, or shows the page count.</summary>
public record NoopData : ReplyData
{
	public override string[] Values => [];

	public static ReplyData Parse(string rest) => new NoopData();
}

internal static class Value
{
	public static Guid? Id(string raw) => Guid.TryParseExact(raw, "N", out var id) ? id : null;

	// TryParse alone accepts any number, so a tampered "999" would become a status
	public static T? Enum<T>(string raw) where T : struct, Enum =>
		System.Enum.TryParse<T>(raw, out var value) && System.Enum.IsDefined(value) ? value : null;

	public static (bool Ok, T? Value) OptionalEnum<T>(string raw) where T : struct, Enum =>
		raw.Length == 0 ? (true, null) : (Enum<T>(raw) is not null, Enum<T>(raw));
}
