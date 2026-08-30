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
    // "2 сезон", "сезон 2", " S2".
    [GeneratedRegex(
        @"(?:[,\s]+(?:season|сезон|сезону)\s*\d+|[,\s]+\d+\s*(?:season|сезон|сезону)|[,\s]+\d+(?:st|nd|rd|th)\s+season|\s+s\d{1,2})\s*$",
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
        text = SeasonSuffix.Replace(text, string.Empty);
        text = FoldTrailingRomanNumeral(text);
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

    private static string FoldTrailingRomanNumeral(string text)
    {
        var match = TrailingRomanNumeral.Match(text);
        if (!match.Success) return text;

        // "Date A Live V" -> "date a live 5", so it equals "Date A Live Season 5" — which AniList
        // carries only in synonyms, not in any title field.
        return string.Concat(text.AsSpan(0, match.Index), " ", RomanNumerals[match.Groups[1].Value]);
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
