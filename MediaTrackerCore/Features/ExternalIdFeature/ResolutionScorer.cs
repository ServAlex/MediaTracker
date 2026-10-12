using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Infrastructure.Matching;

namespace MediaTrackerCore.Features.ExternalIdFeature;

/// <summary>Scores one AniList candidate against what we parsed from the release posts.</summary>
public sealed record ResolutionInput
{
    /// <summary>Aggregated names: <c>Title.AlternativeNames</c> plus every source's names.</summary>
    public required IReadOnlyList<string> Names { get; init; }

    /// <summary>Maximum <c>ParsedSeason</c> across sources. <c>1</c> means unspecified.</summary>
    public required int ParsedSeason { get; init; }

    public required int? Year { get; init; }
}

public static class ResolutionScorer
{
    /// <summary>
    /// Our names, plus a season-augmented variant of each when the season is known.
    /// </summary>
    /// <remarks>
    /// <para>
    /// We keep the season out of stored names on purpose, but AniList puts it <i>in</i> the title:
    /// season two of Clevatess is "Clevatess Season 2" in English and "Clevatess II: …" in romaji.
    /// Comparing bare "Clevatess" against those scores the <b>correct</b> entry lower than the
    /// wrong one — season one matches exactly — so the name signal ends up arguing against the
    /// answer that sequel depth is arguing for.
    /// </para>
    /// <para>
    /// Adding "&lt;name&gt; &lt;season&gt;" as a comparison variant fixes that. It normalizes to the
    /// same shape the season folding produces for "Season 2", "2 сезон" and "S2", so the season-two
    /// entry now matches exactly too, and the two candidates are separated by season evidence
    /// rather than by an artefact of where we happen to store the number.
    /// </para>
    /// <para>
    /// Only when <c>ParsedSeason &gt; 1</c>: <c>1</c> means the release text was silent, and
    /// appending "1" would invent a distinction AniList does not make either.
    /// </para>
    /// </remarks>
    private static List<string> BuildComparableNames(ResolutionInput input)
    {
        var names = input.Names.Where(n => !string.IsNullOrWhiteSpace(n)).ToList();

        if (input.ParsedSeason <= 1) return names;

        // Append rather than replace: plenty of sequel entries carry no season marker in any
        // title field, and those still have to match the bare form.
        return names
            .Concat(names.Select(n => $"{n} {input.ParsedSeason}"))
            .ToList();
    }

    /// <summary>
    /// Produces a 0–100 score plus the facts behind it. Sequel depth is passed in rather than
    /// fetched, because computing it costs an AniList query per candidate.
    /// </summary>
    public static (int Score, List<string> Evidence) Score(
        ResolutionInput input,
        AniListMedia media,
        SequelDepth? sequelDepth)
    {
        var evidence = new List<string>();
        var score = 0;

        // --- Name ---
        // Graded rather than exact-or-nothing. Transliteration between a release team and AniList
        // differs by a character or a word boundary often enough that a binary check throws away
        // most of the signal: "Tabidachi no Yoak" vs "Tabidachi no Yoake" is the same title.
        var ourNames = BuildComparableNames(input);
        var theirNames = media.AllTitles().Where(n => !string.IsNullOrWhiteSpace(n)).ToList();

        var match = NameSimilarity.BestMatch(ourNames, theirNames);

        var (similarityScore, similarityLabel) = match.Similarity switch
        {
            >= 0.999 => (55, "exact"),
            >= 0.92 => (45, "near-exact"),
            >= 0.85 => (33, "close"),
            >= 0.75 => (18, "loose"),
            _ => (0, "no")
        };

        // Containment covers what edit distance cannot: a name that is a *truncation* of the
        // other. Hashtags routinely shorten long titles — "#Jidou_Hanbaiki" for "Jidou Hanbaiki ni
        // Umarekawatta Ore wa Meikyuu wo Samayou" — and against a 45-character title a 12-character
        // prefix scores near zero on edit distance despite being unambiguous.
        //
        // Scored below "close" on purpose: a prefix cannot distinguish between seasons of one show
        // (it matches all of them equally), so it exists to get the right candidates over the
        // confidence floor and let season and year evidence do the discriminating.
        var (containmentScore, containmentLabel) = (match.Containment, match.IsPrefix) switch
        {
            ( >= 0.60, true) => (30, "truncated"),
            ( >= 0.60, false) => (24, "contained"),
            ( >= 0.35, true) => (22, "truncated"),
            ( >= 0.35, false) => (16, "contained"),
            ( >= 0.20, true) => (18, "truncated"),
            ( >= 0.20, false) => (10, "contained"),
            _ => (0, "no")
        };

        if (similarityScore >= containmentScore)
        {
            score += similarityScore;

            evidence.Add(similarityScore > 0
                ? $"Name {similarityLabel} match ({match.Similarity:P0}): '{match.Left}' vs '{match.Right}'."
                : "No name match after normalization.");
        }
        else
        {
            score += containmentScore;

            evidence.Add(
                $"Name {containmentLabel} match ({match.Containment:P0} of the longer form): " +
                $"'{match.ContainedLeft}' vs '{match.ContainedRight}'.");
        }

        // --- Year ---
        var mediaYear = media.SeasonYear ?? media.StartDate?.Year;
        if (input.Year is { } ourYear && mediaYear is { } theirYear)
        {
            var difference = Math.Abs(ourYear - theirYear);
            switch (difference)
            {
                case 0:
                    score += 20;
                    evidence.Add($"Year matches: {theirYear}.");
                    break;
                // A late-year premiere is routinely labelled with the following year by release
                // teams, so one year apart is not evidence against.
                case 1:
                    score += 5;
                    evidence.Add($"Year within one: {ourYear} vs {theirYear}.");
                    break;
                default:
                    score -= 20;
                    evidence.Add($"Year differs by {difference}: {ourYear} vs {theirYear}.");
                    break;
            }
        }

        // --- Season ---
        // Only equality matters here, never the depth value itself — which is why the walk is
        // allowed to stop early and report "at least N". An inexact depth is still conclusive
        // for a mismatch: "at least 3" cannot equal 2.
        if (sequelDepth is { } depth)
        {
            if (input.ParsedSeason > 1)
            {
                if (depth.Matches(input.ParsedSeason))
                {
                    score += 20;
                    evidence.Add($"Sequel depth matches parsed season: {depth.Value}.");
                }
                else
                {
                    score -= 15;
                    evidence.Add($"Sequel depth {depth} differs from parsed season {input.ParsedSeason}.");
                }
            }
            else if (depth.Matches(1))
            {
                // Silence usually means a first season — release teams rarely write "season 1".
                // Scoring nothing here systematically disadvantaged first seasons: a season-3
                // candidate could claim +20 for a confirmed match while the correct first-season
                // entry got nothing, on evidence that was equally available.
                score += 10;
                evidence.Add("First season, consistent with no season stated in the release text.");
            }
            else
            {
                // Mild, not decisive. Silence is ambiguous — it can also mean the parser missed a
                // season marker it should have caught ("Оші но ко 3" yields 1 today).
                score -= 5;
                evidence.Add($"Sequel depth {depth} against no season stated; weak evidence against.");
            }
        }
        else if (input.ParsedSeason > 1)
        {
            evidence.Add($"Parsed season {input.ParsedSeason} stated, but this entry has no season position.");
        }

        // --- Format ---
        // TV and MOVIE are both first-class: the library tracks films as well as series, and a
        // movie entry is a perfectly ordinary thing to be looking for. Only formats that are
        // usually *accompaniments* to a release are penalised — those are what clutter the
        // candidate list for franchises like Attack on Titan.
        var format = media.Format?.ToUpperInvariant();

        switch (format)
        {
            case "TV":
            case "TV_SHORT":
            case "MOVIE":
                score += 5;
                break;

            case "SPECIAL":
            case "MUSIC":
                score -= 5;
                evidence.Add($"Format is {media.Format}.");
                break;

            // ONA and OVA are neither: legitimate releases, but a weaker prior than a TV run.
        }

        return (Math.Clamp(score, 0, 100), evidence);
    }
}
