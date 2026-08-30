using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaTrackerCore.Infrastructure.Matching;

/// <summary>
/// Canonicalises a title so two spellings of the same show compare equal.
/// </summary>
/// <remarks>
/// Shared by external-ID resolution and duplicate scoring — both must fold identically, or a name
/// that resolves against AniList would fail to match its own duplicate.
/// <para>
/// Folding is aggressive on purpose. False collisions between genuinely different series are rare
/// at this level, whereas missed matches from a stray macron or hyphen are common.
/// </para>
/// </remarks>
public static partial class NameNormalizer
{
    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex Whitespace { get; }

    // Trailing season markers in the forms actually observed: "Season 2", "2nd Season",
    // "2 сезон", "сезон 2", " S2". The number is captured, not discarded — see FoldSeasonMarker.
    [GeneratedRegex(
        @"(?:[,\s]+(?:season|сезон|сезону)\s*(?<n>\d+)|[,\s]+(?<n>\d+)\s*(?:season|сезон|сезону)|[,\s]+(?<n>\d+)(?:st|nd|rd|th)\s+season|\s+s(?<n>\d{1,2}))\s*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SeasonSuffix { get; }

    // Only a TRAILING numeral, and never bare "I" — otherwise "I Want to Eat Your Pancreas"
    // would fold its first word to "1".
    [GeneratedRegex(@"\s+(ii|iii|iv|v|vi|vii|viii|ix|x|xi|xii)$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex TrailingRomanNumeral { get; }

    private static readonly Dictionary<string, string> RomanNumerals = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ii"] = "2", ["iii"] = "3", ["iv"] = "4", ["v"] = "5", ["vi"] = "6",
        ["vii"] = "7", ["viii"] = "8", ["ix"] = "9", ["x"] = "10", ["xi"] = "11", ["xii"] = "12"
    };

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;

        var text = value.Trim().ToLowerInvariant();

        text = StripDiacritics(text);      // ō -> o, before anything else reads the letters
        text = FoldSeasonMarker(text);
        text = StripPunctuation(text);
        text = FoldLongVowels(text);

        return Whitespace.Replace(text, " ").Trim();
    }

    /// <summary>True when two names normalize to the same string.</summary>
    public static bool Matches(string? left, string? right)
    {
        var a = Normalize(left);
        return a.Length > 0 && a == Normalize(right);
    }

    /// <summary>
    /// <see cref="Normalize"/> with all whitespace removed.
    /// </summary>
    /// <remarks>
    /// Romaji word segmentation is not standardised: AniList writes "Futsutsuka na Akujo de wa
    /// Gozaimasu ga", a release team writes "…dewa Gozaimasu ga", and the two differ by a single
    /// space. Comparing compact forms makes them equal. Only safe for comparison — never store or
    /// display this, and never send it to a search API, which needs the word boundaries.
    /// </remarks>
    public static string NormalizeCompact(string? value) =>
        Normalize(value).Replace(" ", string.Empty, StringComparison.Ordinal);

    /// <summary>
    /// Reduces any trailing season marker to a bare number, so every notation for the same season
    /// lands on the same string.
    /// </summary>
    /// <remarks>
    /// Both branches must produce the same shape or they never meet. "Date A Live V" and "Date A
    /// Live Season 5" are the same show — the former is AniList's title, the latter appears only
    /// in its synonyms — and both normalize to "date a live 5".
    /// <para>
    /// The number is kept rather than deleted. Deleting it would make season 1 and season 5
    /// normalize identically, and <c>ParsedSeason</c> cannot be relied on to separate them: it
    /// defaults to 1 whenever the release text is silent, so it is frequently "unspecified"
    /// rather than "one".
    /// </para>
    /// </remarks>
    private static string FoldSeasonMarker(string text)
    {
        var season = SeasonSuffix.Match(text);
        if (season.Success)
            return string.Concat(text.AsSpan(0, season.Index).TrimEnd(), " ", season.Groups["n"].Value);

        var numeral = TrailingRomanNumeral.Match(text);
        if (numeral.Success)
            return string.Concat(text.AsSpan(0, numeral.Index).TrimEnd(), " ", RomanNumerals[numeral.Groups[1].Value]);

        return text;
    }

    private static string StripDiacritics(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);

        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string StripPunctuation(string text)
    {
        var sb = new StringBuilder(text.Length);

        foreach (var ch in text)
            sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');   // "Kishi-sama" -> "kishi sama"

        return sb.ToString();
    }

    /// <summary>
    /// Collapses romaji long vowels: "Odekakechuu", "Odekakechū" and "Odekakechu" are one word.
    /// Transliteration conventions differ between release teams and databases.
    /// </summary>
    private static string FoldLongVowels(string text) => text
        .Replace("ou", "o", StringComparison.Ordinal)
        .Replace("oo", "o", StringComparison.Ordinal)
        .Replace("uu", "u", StringComparison.Ordinal)
        .Replace("aa", "a", StringComparison.Ordinal)
        .Replace("ee", "e", StringComparison.Ordinal);
}
