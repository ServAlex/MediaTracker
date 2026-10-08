using MediaTrackerContracts.Duplicates;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.Matching;

namespace MediaTrackerCore.Features.DuplicateDetection;

public sealed record MatchScore(int Score, MatchTier Tier, List<MatchEvidence> Evidence);

/// <summary>
/// How likely two titles are one: a score and the facts behind it. Weights and tiers are the
/// starter table in duplicate-detection.md, to be tuned against the labelled pairs.
/// </summary>
/// <remarks>
/// Never produces <see cref="MatchTier.Certain"/>: two approved holders of one id cannot coexist,
/// because approving the second merges it.
/// </remarks>
public static class DuplicateScorer
{
    public static MatchScore Score(MatchSubject a, MatchSubject b)
    {
        var evidence = new List<MatchEvidence>();

        ScoreIds(a, b, evidence);
        ScoreNames(a, b, evidence);
        ScoreSeasons(a, b, evidence);
        ScoreYears(a, b, evidence);
        ScoreTags(a, b, evidence);

        var score = Math.Clamp(evidence.Sum(e => e.Weight), 0, 100);
        return new MatchScore(score, TierOf(score), evidence);
    }

    public static MatchTier TierOf(int score) => score switch
    {
        >= 70 => MatchTier.Strong,
        >= 40 => MatchTier.Probable,
        >= 20 => MatchTier.Weak,
        _ => MatchTier.Discarded
    };

    private static void ScoreIds(MatchSubject a, MatchSubject b, List<MatchEvidence> evidence)
    {
        if (a.AniListId is not { } left || b.AniListId is not { } right) return;

        var bothApproved = a.IdState == ResolutionState.Approved && b.IdState == ResolutionState.Approved;
        var states = $"{a.IdState} / {b.IdState}";

        if (left == right)
            Add(evidence, "IdMatch", $"Same AniList id {left} ({states}).", 45);
        else if (bothApproved)
            Add(evidence, "IdConflict", $"AniList ids differ, both approved: {left} vs {right}.", -40);
        else
            Add(evidence, "IdConflict", $"AniList ids differ: {left} vs {right} ({states}).", -15);
    }

    private static void ScoreNames(MatchSubject a, MatchSubject b, List<MatchEvidence> evidence)
    {
        var match = NameSimilarity.BestMatch(a.Names, b.Names);

        var (weight, label) = match.Similarity switch
        {
            >= 0.999 => (40, "exact"),
            >= 0.92 => (32, "near-exact"),
            >= 0.85 => (24, "close"),
            >= 0.75 => (12, "loose"),
            _ => (0, null)
        };

        // A name that is the start of the other: one team's "Перекур за супермаркетом" against
        // another's "Перекур за супермаркетом з тобою", or a hashtag shortening a long romaji
        // title. Edit distance undervalues it because the lengths differ. The resolver's bands,
        // scaled to this table and kept below "close" for the same reason: a prefix matches every
        // season of a show alike, so it lifts a pair into view and leaves the rest to other evidence.
        var (containment, containmentLabel) = (match.Containment, match.IsPrefix) switch
        {
            ( >= 0.60, true) => (22, "truncated"),
            ( >= 0.60, false) => (17, "contained"),
            ( >= 0.35, true) => (16, "truncated"),
            ( >= 0.35, false) => (12, "contained"),
            ( >= 0.20, true) => (13, "truncated"),
            ( >= 0.20, false) => (7, "contained"),
            _ => (0, null)
        };

        if (containment > weight)
        {
            // The match pairs names by side; the sentence wants the shorter one first.
            var (shorter, longer) = match.ContainedLeft!.Length <= match.ContainedRight!.Length
                ? (match.ContainedLeft, match.ContainedRight)
                : (match.ContainedRight, match.ContainedLeft);
            Add(evidence, "NameContained",
                $"Name {containmentLabel} ({match.Containment:P0} of the longer): '{shorter}' in '{longer}'.",
                containment);
        }
        else if (label is not null)
            Add(evidence, "Name", $"Name {label} ({match.Similarity:P0}): '{match.Left}' vs '{match.Right}'.", weight);
    }

    /// <remarks>
    /// Depth against depth when both are known; otherwise one side's depth against the other's
    /// stated season, the comparison the resolver makes too. Never both, so the same fact is not
    /// counted twice. A stated season of 1 is "unspecified" and says nothing.
    /// <para>
    /// Agreement counts once: when both posts state the same season, a depth agreeing with it
    /// adds nothing. Two seasons alike are no evidence of one title on their own, and counted
    /// twice they reached Weak, so every two posts of one season surfaced as a pair.
    /// Disagreements still count each, as they did.
    /// </para>
    /// </remarks>
    private static void ScoreSeasons(MatchSubject a, MatchSubject b, List<MatchEvidence> evidence)
    {
        var statedAlike = a.ParsedSeason > 1 && a.ParsedSeason == b.ParsedSeason;

        if (a.SequelDepth is { } leftDepth && b.SequelDepth is { } rightDepth)
        {
            if (leftDepth != rightDepth)
                Add(evidence, "SequelDepth", $"Sequel depth differs: {leftDepth} vs {rightDepth}.", -20);
            else if (!statedAlike)
                Add(evidence, "SequelDepth", $"Sequel depth {leftDepth} on both.", 10);
        }
        else if (a.SequelDepth is { } depth && b.ParsedSeason > 1)
            ScoreDepthAgainstStated(depth, b.ParsedSeason, statedAlike, evidence);
        else if (b.SequelDepth is { } otherDepth && a.ParsedSeason > 1)
            ScoreDepthAgainstStated(otherDepth, a.ParsedSeason, statedAlike, evidence);

        if (a.ParsedSeason > 1 && b.ParsedSeason > 1)
        {
            if (a.ParsedSeason == b.ParsedSeason)
                Add(evidence, "ParsedSeason", $"Both posts state season {a.ParsedSeason}.", 10);
            else
                Add(evidence, "ParsedSeason", $"Posts state different seasons: {a.ParsedSeason} vs {b.ParsedSeason}.", -20);
        }
    }

    /// <param name="statedAlike">Both posts state the same season, which then counts instead.</param>
    private static void ScoreDepthAgainstStated(int depth, int stated, bool statedAlike, List<MatchEvidence> evidence)
    {
        // Below two posts agreeing: a depth is the resolver's reading of AniList, which can be wrong.
        if (depth == stated)
        {
            if (!statedAlike)
                Add(evidence, "DepthVsStatedSeason", $"Sequel depth {depth} matches the other post's season {stated}.", 8);
        }
        else
            Add(evidence, "DepthVsStatedSeason", $"Sequel depth {depth} differs from the other post's season {stated}.", -20);
    }

    private static void ScoreYears(MatchSubject a, MatchSubject b, List<MatchEvidence> evidence)
    {
        if (a.Year is not { } left || b.Year is not { } right) return;

        if (left == right)
            Add(evidence, "Year", $"Same year {left}.", 10);
        else if (Math.Abs(left - right) > 1)
            Add(evidence, "Year", $"Years differ: {left} vs {right}.", -15);
    }

    private static void ScoreTags(MatchSubject a, MatchSubject b, List<MatchEvidence> evidence)
    {
        var left = a.SourceTags.Select(NameNormalizer.NormalizeCompact).Where(t => t.Length > 0).ToHashSet();
        var shared = b.SourceTags.Where(t => left.Contains(NameNormalizer.NormalizeCompact(t))).ToList();

        if (shared.Count > 0)
            Add(evidence, "TagOverlap", $"Shared source tags: {string.Join(", ", shared.Distinct())}.", 5);
    }

    private static void Add(List<MatchEvidence> evidence, string code, string detail, int weight) =>
        evidence.Add(new MatchEvidence { Code = code, Detail = detail, Weight = weight });
}
