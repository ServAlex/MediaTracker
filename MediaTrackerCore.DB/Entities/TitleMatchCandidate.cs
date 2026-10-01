using MediaTrackerContracts.Duplicates;
using System.ComponentModel.DataAnnotations;

namespace MediaTrackerCore.DB.Entities;

/// <summary>
/// A proposed duplicate pair awaiting review. The pair is stored ordered by id
/// (<c>TitleAId &lt; TitleBId</c>) so <c>(A,B)</c> and <c>(B,A)</c> cannot both exist.
/// </summary>
public class TitleMatchCandidate
{
    public Guid Id { get; set; }

    public Guid TitleAId { get; set; }
    public Title? TitleA { get; set; }

    public Guid TitleBId { get; set; }
    public Title? TitleB { get; set; }

    /// <summary>Aggregate confidence, 0–100. For sorting and thresholds; the evidence is what a
    /// reviewer actually decides on.</summary>
    public int Score { get; set; }

    public MatchTier Tier { get; set; }

    /// <summary>
    /// The facts the score was derived from. Stored rather than recomputed so a reviewer sees the
    /// reasoning that existed at detection time, not the reasoning a since-changed scorer would
    /// produce now.
    /// </summary>
    public List<MatchEvidence> Evidence { get; set; } = [];

    public MatchCandidateState State { get; set; } = MatchCandidateState.Pending;

    public DateTime DetectedAt { get; set; }
}

/// <summary>One fact contributing to a match score.</summary>
public class MatchEvidence
{
    /// <summary>Stable identifier, e.g. <c>NameExactNormalized</c>. Safe to switch on.</summary>
    [StringLength(64)]
    public required string Code { get; set; }

    /// <summary>Human-readable detail, e.g. <c>"romaji exact after normalization: nyaight..."</c>.</summary>
    [StringLength(1000)]
    public required string Detail { get; set; }

    /// <summary>Signed contribution to the score.</summary>
    public int Weight { get; set; }
}
