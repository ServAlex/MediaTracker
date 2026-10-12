using System.ComponentModel.DataAnnotations;

namespace MediaTrackerCore.Features.ExternalIdFeature;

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
    /// <remarks>
    /// Compared against the <i>pre-depth</i> score, which tops out around 80 (exact name, matching
    /// year, known format). Setting it above that disables the early exit entirely.
    /// </remarks>
    [Range(0, 100)]
    public int GoodEnoughScore { get; set; } = 75;

    /// <summary>
    /// How many leading candidates get a sequel-depth walk. Each costs one AniList query per hop,
    /// so this is the main lever on query volume per resolution.
    /// </summary>
    [Range(1, 10)]
    public int DepthCandidates { get; set; } = 5;

    /// <summary>Guard against cycles in AniList's relation graph when walking prequels.</summary>
    [Range(1, 20)]
    public int MaxSequelDepth { get; set; } = 12;

    public int MaxRateLimitRetries { get; set; } = 3;

    /// <summary>
    /// How long AniList entries and computed sequel depths stay cached, keyed by AniList id.
    /// </summary>
    /// <remarks>
    /// Long by design. Relations change rarely — new entries appear at the start of a season and
    /// existing links effectively never move — and a stale answer costs only a re-run of
    /// resolution. The cache matters most *within* one resolution, where sequel candidates share
    /// a prequel chain and would otherwise each re-walk it.
    /// </remarks>
    public TimeSpan MediaCacheDuration { get; set; } = TimeSpan.FromHours(12);

    /// <summary>
    /// Re-run duplicate detection when a human approves an id, since an approved match is what
    /// makes the Certain tier possible. A switch until its cost has been measured.
    /// </summary>
    public bool DetectDuplicatesOnApproval { get; set; } = true;
}
