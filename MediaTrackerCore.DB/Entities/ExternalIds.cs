using MediaTrackerContracts.Titles;
using System.ComponentModel.DataAnnotations;

namespace MediaTrackerCore.DB.Entities;

/// <summary>
/// External identifiers for a title. Owned by <see cref="Title"/>.
/// </summary>
/// <remarks>
/// Only <see cref="AniListId"/> is resolved by query; MAL and AniDB IDs come from a local
/// cross-reference join (arm-server over Fribb's anime-lists). AniDB's own API is never called —
/// its rate limits make it unusable as a resolver.
/// </remarks>
public class ExternalIds
{
    public int? AniListId { get; set; }

    public int? MalId { get; set; }

    public int? AniDbId { get; set; }

    public ResolutionState State { get; set; } = ResolutionState.Unresolved;

    public DateTime? ResolvedAt { get; set; }

    /// <summary>Who or what approved it, when <see cref="State"/> is Approved.</summary>
    [StringLength(255)]
    public string? ApprovedBy { get; set; }

    public string? AniListUrl => AniListId is null ? null : $"https://anilist.co/anime/{AniListId}";
    public string? MalUrl => MalId is null ? null : $"https://myanimelist.net/anime/{MalId}";
    public string? AniDbUrl => AniDbId is null ? null : $"https://anidb.net/anime/{AniDbId}";
}

/// <summary>
/// One AniList search hit considered during resolution. The full candidate set is retained, not
/// just the winner: two titles whose top picks differ but whose candidate sets intersect is itself
/// a signal, and it lets a reviewer pick a different entry without re-querying.
/// </summary>
public class ExternalIdCandidate
{
    public int AniListId { get; set; }

    [StringLength(500)]
    public string? RomajiTitle { get; set; }

    [StringLength(500)]
    public string? EnglishTitle { get; set; }

    public int? SeasonYear { get; set; }

    public AiringSeason? Season { get; set; }

    /// <summary>Set only when AniList knows the full date.</summary>
    public DateTime? StartDate { get; set; }

    /// <summary>Position in the prequel chain. Not a season label — see the docs.</summary>
    public int? SequelDepth { get; set; }

    public int? Episodes { get; set; }

    /// <summary>Resolver confidence, 0–100.</summary>
    public int Score { get; set; }

    /// <summary>Human-readable reasons this candidate scored as it did.</summary>
    public List<string> Evidence { get; set; } = [];
}
