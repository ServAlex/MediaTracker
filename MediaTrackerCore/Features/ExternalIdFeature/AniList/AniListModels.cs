using System.Text.Json.Serialization;

namespace MediaTrackerCore.Features.ExternalIdFeature.AniList;

/// <summary>One AniList media entry, trimmed to the fields resolution actually uses.</summary>
public sealed record AniListMedia
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("idMal")] public int? IdMal { get; init; }
    [JsonPropertyName("title")] public AniListTitle? Title { get; init; }
    [JsonPropertyName("synonyms")] public IReadOnlyList<string> Synonyms { get; init; } = [];
    [JsonPropertyName("format")] public string? Format { get; init; }
    [JsonPropertyName("season")] public string? Season { get; init; }
    [JsonPropertyName("seasonYear")] public int? SeasonYear { get; init; }
    [JsonPropertyName("episodes")] public int? Episodes { get; init; }
    [JsonPropertyName("startDate")] public AniListDate? StartDate { get; init; }
    [JsonPropertyName("relations")] public AniListRelationConnection? Relations { get; init; }

    /// <summary>Every name AniList knows for this entry, for matching against ours.</summary>
    public IEnumerable<string> AllTitles()
    {
        if (Title?.Romaji is { Length: > 0 } romaji) yield return romaji;
        if (Title?.English is { Length: > 0 } english) yield return english;
        if (Title?.Native is { Length: > 0 } native) yield return native;

        // Synonyms matter more than they look: "Date A Live Season 5" exists ONLY here — the
        // entry itself is titled "Date A Live V".
        foreach (var synonym in Synonyms)
            if (!string.IsNullOrWhiteSpace(synonym)) yield return synonym;
    }
}

public sealed record AniListTitle
{
    [JsonPropertyName("romaji")] public string? Romaji { get; init; }
    [JsonPropertyName("english")] public string? English { get; init; }
    [JsonPropertyName("native")] public string? Native { get; init; }
}

public sealed record AniListDate
{
    [JsonPropertyName("year")] public int? Year { get; init; }
    [JsonPropertyName("month")] public int? Month { get; init; }
    [JsonPropertyName("day")] public int? Day { get; init; }

    public DateTime? ToDateTime() =>
        Year is { } y && Month is { } m && Day is { } d
            ? new DateTime(y, m, d, 0, 0, 0, DateTimeKind.Utc)
            : null;
}

public sealed record AniListRelationConnection
{
    [JsonPropertyName("edges")] public IReadOnlyList<AniListRelationEdge> Edges { get; init; } = [];
}

public sealed record AniListRelationEdge
{
    /// <summary>"PREQUEL", "SEQUEL", "SIDE_STORY", …</summary>
    [JsonPropertyName("relationType")] public string? RelationType { get; init; }

    [JsonPropertyName("node")] public AniListMedia? Node { get; init; }
}
