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

    /// <summary>Best similarity across the cross product of two name sets.</summary>
    public static (double Score, string? Left, string? Right) BestMatch(
        IEnumerable<string> left,
        IEnumerable<string> right)
    {
        var rightList = right.ToList();

        double best = 0;
        string? bestLeft = null;
        string? bestRight = null;

        foreach (var l in left)
        {
            foreach (var r in rightList)
            {
                var score = Compare(l, r);
                if (score <= best) continue;

                best = score;
                bestLeft = l;
                bestRight = r;

                if (best >= 1) return (best, bestLeft, bestRight);
            }
        }

        return (best, bestLeft, bestRight);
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
