namespace MediaTrackerCore.Infrastructure.Matching;

/// <summary>
/// Similarity between two names, for the band between "identical" and "unrelated".
/// </summary>
/// <remarks>
/// Exists because exact-or-nothing scoring is wrong on real data: a release team's transliteration
/// differing from AniList's by one character ("Tabidachi no Yoak" vs "Tabidachi no Yoake") is the
/// same title, but a bare containment check scores it barely above unrelated.
/// <para>
/// Shared with duplicate scoring in phase 4 — both must rank pairs the same way, or a title that
/// resolves cleanly could fail to match its own duplicate.
/// </para>
/// </remarks>
public static class NameSimilarity
{
    /// <summary>
    /// Ratio in [0, 1] over normalized forms: <c>1 - distance / max(length)</c>.
    /// </summary>
    /// <remarks>
    /// Compares <see cref="NameNormalizer.NormalizeCompact"/> forms, so a word-boundary difference
    /// ("dewa" vs "de wa") costs nothing. Romaji word segmentation is genuinely unstandardised
    /// between release teams and databases, so it carries no signal worth preserving.
    /// </remarks>
    public static double Compare(string? left, string? right)
    {
        var a = NameNormalizer.NormalizeCompact(left);
        var b = NameNormalizer.NormalizeCompact(right);

        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1;

        // Cheap reject: strings of very different lengths cannot score well, and skipping them
        // keeps the all-pairs comparison in phase 4 affordable.
        var longest = Math.Max(a.Length, b.Length);
        if (Math.Min(a.Length, b.Length) * 2 < longest) return 0;

        var distance = EditDistance(a, b, longest);
        return 1.0 - (double)distance / longest;
    }

    /// <summary>
    /// Shortest compact form that may be considered a truncation. Below this, containment is
    /// coincidence: three or four letters are a prefix of far too many unrelated titles.
    /// </summary>
    private const int MinimumContainmentLength = 8;

    /// <summary>
    /// The best pairing between two name sets, by edit similarity and by containment separately.
    /// </summary>
    /// <remarks>
    /// Both are reported because they fail on different inputs. Edit distance handles spelling
    /// drift but collapses when the strings differ greatly in length; containment handles
    /// truncation but says nothing about how well the overlapping part matches.
    /// </remarks>
    public static NameMatch BestMatch(IEnumerable<string> left, IEnumerable<string> right)
    {
        var rightList = right.ToList();
        var result = new NameMatch();

        foreach (var l in left)
        {
            var a = NameNormalizer.NormalizeCompact(l);
            if (a.Length == 0) continue;

            foreach (var r in rightList)
            {
                var b = NameNormalizer.NormalizeCompact(r);
                if (b.Length == 0) continue;

                var similarity = Compare(l, r);
                if (similarity > result.Similarity)
                    result = result with { Similarity = similarity, Left = l, Right = r };

                var (shorter, longer) = a.Length <= b.Length ? (a, b) : (b, a);

                if (shorter.Length < MinimumContainmentLength) continue;
                if (shorter.Length == longer.Length) continue;      // handled by Similarity
                if (!longer.Contains(shorter, StringComparison.Ordinal)) continue;

                var coverage = (double)shorter.Length / longer.Length;
                if (coverage <= result.Containment) continue;

                result = result with
                {
                    Containment = coverage,
                    // Truncation happens at the end, so a prefix is far likelier to be a shortened
                    // form than a match somewhere in the middle of the title.
                    IsPrefix = longer.StartsWith(shorter, StringComparison.Ordinal),
                    ContainedLeft = l,
                    ContainedRight = r
                };
            }
        }

        return result;
    }

    /// <summary>Levenshtein distance, abandoned once it exceeds <paramref name="cutoff"/>.</summary>
    private static int EditDistance(string a, string b, int cutoff)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];

        for (var j = 0; j <= b.Length; j++) previous[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            var rowMinimum = current[0];

            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + cost);

                rowMinimum = Math.Min(rowMinimum, current[j]);
            }

            if (rowMinimum > cutoff) return cutoff + 1;

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}

/// <summary>Best pairing found between two name sets.</summary>
/// <param name="Similarity">Edit similarity in [0, 1] over compact normalized forms.</param>
/// <param name="Containment">
/// Fraction of the longer name covered by the shorter, when one contains the other. Zero when
/// neither contains the other or the shorter is too short to be meaningful.
/// </param>
/// <param name="IsPrefix">Whether the containment was at the start of the longer name.</param>
public readonly record struct NameMatch(
    double Similarity = 0,
    double Containment = 0,
    bool IsPrefix = false,
    string? Left = null,
    string? Right = null,
    string? ContainedLeft = null,
    string? ContainedRight = null);