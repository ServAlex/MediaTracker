using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;

namespace MediaTrackerCore.Features.DuplicateDetection;

/// <summary>What duplicate scoring reads from one title.</summary>
/// <param name="ParsedSeason">Maximum across sources; <c>1</c> means unspecified.</param>
/// <param name="Year">AniList's airing year, else the earliest year a source stated.</param>
public sealed record MatchSubject(
    IReadOnlyList<string> Names,
    int? AniListId,
    ResolutionState IdState,
    int? SequelDepth,
    int ParsedSeason,
    int? Year,
    IReadOnlyList<string> SourceTags)
{
    /// <remarks>Needs <see cref="Title.Sources"/> loaded unfiltered.</remarks>
    public static MatchSubject From(Title title) => new(
        title.AggregatedNames,
        title.ExternalIds.AniListId,
        title.ExternalIds.State,
        title.SequelDepth,
        title.Sources.Select(s => s.ParsedSeason).DefaultIfEmpty(1).Max(),
        title.AiringYear ?? title.Sources.Where(s => s.Year is not null).Min(s => s.Year),
        [.. title.Sources.SelectMany(s => s.Tags)]);
}
