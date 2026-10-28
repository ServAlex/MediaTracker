namespace MediaTracker.Ai.ReleaseParsing;

/// <summary>
/// Structured metadata extracted from a release post, after deterministic validation.
/// </summary>
/// <remarks>
/// The domain shape. The model's wire shape is <c>ReleaseParseResponse</c>, which differs where
/// JSON-schema constraints and domain sense disagree — most visibly <see cref="Year"/>, a string
/// on the wire and an <see langword="int"/> here.
/// </remarks>
public sealed record ParsedRelease
{
	/// <summary>
	/// Every name for this title, ordered by language priority (Ukrainian &gt; Russian &gt;
	/// English &gt; Japanese). Never carries a season marker.
	/// </summary>
	public required IReadOnlyList<string> Names { get; init; }

	/// <summary>
	/// Season as stated in the release text. <b><c>1</c> means "unspecified"</b> — it is the
	/// default when the text is silent, so consumers must not read it as a positive assertion.
	/// </summary>
	public required int Season { get; init; }

	/// <summary>Release year, or <see langword="null"/> when the text does not state one.</summary>
	public required int? Year { get; init; }

	/// <summary>
	/// A second or later part (<c>частина 2</c>, <c>Part 2</c>), or <see langword="null"/>. No season
	/// number names it: <see cref="Season"/> is whatever the post printed beside it.
	/// </summary>
	public int? Part { get; init; }

	/// <summary>Tags belonging to this title, verbatim from the post, including the leading '#'.</summary>
	public required IReadOnlyList<string> Tags { get; init; }

	/// <summary>The highest-priority name, or an empty string when none survived.</summary>
	public string PrimaryName => Names.Count > 0 ? Names[0] : string.Empty;
}
