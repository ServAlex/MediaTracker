using System.ComponentModel;
using System.Text.Json.Serialization;

namespace MediaTracker.Ai.ReleaseParsing;

/// <summary>
/// Structured metadata extracted from a release post. Doubles as the model's structured-output
/// target, so every property is non-optional (nullable where a value may be absent): strict
/// JSON-schema mode requires all properties in <c>required</c> with <c>additionalProperties:
/// false</c>. Only JSON primitives — no <c>DateTime</c>, <c>Uri</c> or <c>TimeSpan</c>.
/// </summary>
public sealed record ParsedRelease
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
        "not indicate one. 'S2', '2 сезон' and a trailing '_2' on a tag all mean 2. Episode " +
        "counts such as 'серія 1 з 12' or '24/24' never set the season.")]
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

    /// <summary>The highest-priority name, or an empty string when none survived.</summary>
    [JsonIgnore]
    public string PrimaryName => Names.Count > 0 ? Names[0] : string.Empty;
}
