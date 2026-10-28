using System.Linq.Expressions;
using MediaTrackerContracts.Titles;

namespace MediaTrackerTelegramBot.Messaging.Buttons;

/// <summary>
/// What a button carries. Each variant writes its own values and reads them back, so the
/// codec never inspects a type; it lives beside its handler and names itself with
/// <see cref="ButtonTagAttribute"/>. As JSON it is what goes to
/// <see cref="DB.Entities.CallbackDataCache"/> when a payload will not fit inline.
/// </summary>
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

/// <summary>
/// Which title list a title was opened from, and where in it: the same filter a list page carries,
/// and a position rather than a title id, so stepping finds what is there now.
/// </summary>
public record TitleListFilter(string? Query, TitleStatus? Status, ResolutionState? State, bool SeveralSources = false)
{
	private const string Several = "s";

	public static TitleListFilter Of(string? query, TitleStatus? status, ResolutionState? state, bool severalSources = false) =>
		new(string.IsNullOrWhiteSpace(query) ? null : query, status, state, severalSources);

	// The query is free text, so it goes last and needs no escaping.
	public string[] Values => [Status?.ToString() ?? "", State?.ToString() ?? "", SeveralSources ? Several : "", Query ?? ""];

	public static TitleListFilter? Parse(string status, string state, string several, string query) =>
		(Value.OptionalEnum<TitleStatus>(status), Value.OptionalEnum<ResolutionState>(state), several) is ((true, var s), (true, var r), "" or Several)
			? Of(query, s, r, several == Several)
			: null;
}

/// <summary>Where in which title list a title was opened, so what acts on it can come back there.</summary>
public record ListPosition(int At, TitleListFilter Filter)
{
	// The filter ends in free text, so a position is always last.
	public string[] Values => [At.ToString(), .. Filter.Values];

	public static ListPosition? Parse(string rest) =>
		rest.Split(':', 5) is [var at, var status, var state, var several, var query]
		&& int.TryParse(at, out var position) && position >= 0
		&& TitleListFilter.Parse(status, state, several, query) is { } filter
			? new ListPosition(position, filter)
			: null;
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

internal static class Value
{
	public static Guid? Id(string raw) => Guid.TryParseExact(raw, "N", out var id) ? id : null;

	// TryParse alone accepts any number, so a tampered "999" would become a status
	public static T? Enum<T>(string raw) where T : struct, Enum =>
		System.Enum.TryParse<T>(raw, out var value) && System.Enum.IsDefined(value) ? value : null;

	public static (bool Ok, T? Value) OptionalEnum<T>(string raw) where T : struct, Enum =>
		raw.Length == 0 ? (true, null) : (Enum<T>(raw) is not null, Enum<T>(raw));
}
