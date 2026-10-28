using System.ComponentModel;
using System.Text.Json.Serialization;

namespace MediaTracker.Ai.ReleaseParsing;

/// <summary>
/// The model's structured-output target — the wire shape, not the domain shape.
/// </summary>
/// <remarks>
/// Separate from <see cref="ParsedRelease"/> because the two have different constraints. Strict
/// JSON-schema mode requires every property in <c>required</c> with <c>additionalProperties:
/// false</c>, and the types must stay JSON-primitive. <see cref="Year"/> in particular is a
/// <see langword="string"/> here to stop a model inventing <c>0</c> for an absent year; the
/// validator converts it to <see langword="int"/> on the way out.
/// </remarks>
internal sealed record ReleaseParseResponse
{
	[JsonPropertyName("names")]
	[Description(
		"Every name for this title, ordered by language priority: Ukrainian first, then " +
		"Russian, then English, then Japanese. The first entry is the primary name. Each name " +
		"appears in its most complete form — if a tag gives a shorter version of a name found " +
		"elsewhere, only the longer one is listed. Names never contain a season marker and " +
		"never end in punctuation. Sentence case: first word capitalized, remaining words " +
		"lowercase, except proper nouns which keep their capitalization. Never empty.")]
	public required IReadOnlyList<string> Names { get; init; }

	[JsonPropertyName("season")]
	[Description(
		"Season number, reported here and never inside a name. Defaults to 1 when the text does " +
		"not indicate one. 'S2', '2 сезон', a trailing '_2' on a tag and a bare number right after " +
		"the title all mean 2, unless the number is part of the title. Episode counts such as " +
		"'серія 1 з 12' or '24/24' never set the season, and neither does a part ('частина 2', 'Part 2').")]
	public required int Season { get; init; }

	[JsonPropertyName("year")]
	[Description("Release year as a 4-digit string, or null when the text does not state one.")]
	public required string? Year { get; init; }

	[JsonPropertyName("tags")]
	[Description(
		"The subset of the supplied candidate tags that belong to this specific title. " +
		"Copied verbatim from the candidate list, including the leading '#'. Never modified, " +
		"never invented. Empty array if none apply.")]
	public required IReadOnlyList<string> Tags { get; init; }
}
