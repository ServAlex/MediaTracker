using MediaTrackerCore.Features.ExternalIds.AniList;
using MediaTrackerCore.Infrastructure.Matching;

namespace MediaTrackerCore.Features.ExternalIds;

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
    /// Produces a 0–100 score plus the facts behind it. Sequel depth is passed in rather than
    /// fetched, because computing it costs an AniList query per candidate.
    /// </summary>
    public static (int Score, List<string> Evidence) Score(
        ResolutionInput input,
        AniListMedia media,
        int? sequelDepth)
    {
        var evidence = new List<string>();
        var score = 0;

        // --- Name ---
        var ourNames = input.Names.Select(NameNormalizer.Normalize).Where(n => n.Length > 0).ToHashSet();
        var theirNames = media.AllTitles().Select(NameNormalizer.Normalize).Where(n => n.Length > 0).ToList();

        var exact = theirNames.FirstOrDefault(ourNames.Contains);
        if (exact is not null)
        {
            score += 55;
            evidence.Add($"Name exact after normalization: '{exact}'.");
        }
        else
        {
            var contained = theirNames.FirstOrDefault(t => ourNames.Any(o => o.Contains(t) || t.Contains(o)));
            if (contained is not null)
            {
                score += 25;
                evidence.Add($"Name partially matches: '{contained}'.");
            }
            else
            {
                evidence.Add("No name match after normalization.");
            }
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
        // ParsedSeason == 1 means "the text said nothing", not "season one". Scoring it as
        // agreement would reward every candidate equally; scoring it as conflict would penalise
        // correct matches for shows like Final Season Part 2, whose posts carry no digit at all.
        if (input.ParsedSeason > 1 && sequelDepth is { } depth)
        {
            if (depth == input.ParsedSeason)
            {
                score += 20;
                evidence.Add($"Sequel depth matches parsed season: {depth}.");
            }
            else
            {
                score -= 15;
                evidence.Add($"Sequel depth {depth} differs from parsed season {input.ParsedSeason}.");
            }
        }
        else if (input.ParsedSeason == 1)
        {
            evidence.Add("Parsed season unspecified; not scored.");
        }

        // --- Format ---
        if (string.Equals(media.Format, "TV", StringComparison.OrdinalIgnoreCase))
        {
            score += 5;
        }
        else if (media.Format is { Length: > 0 })
        {
            score -= 5;
            evidence.Add($"Format is {media.Format}, not TV.");
        }

        return (Math.Clamp(score, 0, 100), evidence);
    }
}
