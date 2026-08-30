using System.ComponentModel.DataAnnotations;

namespace MediaTrackerCore.Features.ExternalIds;

public sealed class ExternalIdOptions
{
    public const string SectionName = "ExternalIds";

    public Uri AniListEndpoint { get; set; } = new("https://graphql.anilist.co");

    /// <summary>Compose service name, not localhost — see project-overview.md.</summary>
    public Uri ArmServerBaseUrl { get; set; } = new("http://arm-server:3000");

    /// <summary>
    /// AniList documents 90 requests/minute. Kept well under it: there is also an undocumented
    /// burst limiter, and nothing here is latency-sensitive.
    /// </summary>
    [Range(1, 90)]
    public int AniListRequestsPerMinute { get; set; } = 40;

    /// <summary>How many of a title's names to search with before giving up.</summary>
    [Range(1, 10)]
    public int MaxSearchNames { get; set; } = 4;

    /// <summary>Candidates kept per search.</summary>
    [Range(1, 25)]
    public int ResultsPerSearch { get; set; } = 10;

    /// <summary>
    /// Score at or above which the winner is written as <c>Provisional</c>. Below it, candidates
    /// are stored and the title is left <c>NoMatch</c> for a human to pick from.
    /// </summary>
    [Range(0, 100)]
    public int MinimumScoreToWrite { get; set; } = 50;

    /// <summary>
    /// Stop searching early once a candidate scores this well. Saves queries on the common case
    /// where the first name is a clean hit.
    /// </summary>
    [Range(0, 100)]
    public int GoodEnoughScore { get; set; } = 85;

    /// <summary>Guard against cycles in AniList's relation graph when walking prequels.</summary>
    [Range(1, 20)]
    public int MaxSequelDepth { get; set; } = 12;

    public int MaxRateLimitRetries { get; set; } = 3;
}
