using System.Text.RegularExpressions;

namespace MediaTracker.Ai.ReleaseParsing;

/// <summary>
/// Pulls hashtag candidates out of a message deterministically. The model never invents
/// tags — it only chooses from what this produces, which makes "tags are preserved
/// verbatim" a guarantee rather than an instruction.
/// </summary>
internal static partial class TagExtractor
{
    // A tag body is letters/digits/underscore. An optional @channel suffix may follow.
    // Trailing punctuation (e.g. "#Засніжена_земля.") is deliberately excluded.
    [GeneratedRegex(@"#[\p{L}\p{N}_]+(?:@[A-Za-z0-9_]+)?", RegexOptions.Compiled)]
    private static partial Regex TagPattern { get; }

    // Only markers that appear as a *suffix token* on an otherwise identical tag.
    // Whole-tag generic words like "#Озвучення" are the model's problem, not the regex's.
    private static readonly string[] DubMarkers = ["mvo", "dub", "даб", "дуб"];
    private static readonly string[] SubMarkers = ["sub", "саб", "суб"];

    public static IReadOnlyList<string> Extract(string text)
    {
        var raw = TagPattern.Matches(text)
            .Select(m => m.Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var afterChannelCollapse = CollapseChannelVariants(raw);
        return DropSubtitleDuplicates(afterChannelCollapse);
    }

    /// <summary>
    /// Where "#tag" and "#tag@channel" both occur, keep the bare form. Where only the
    /// @-suffixed form occurs, keep it as-is — the verbatim rule outranks tidiness.
    /// </summary>
    private static List<string> CollapseChannelVariants(List<string> tags)
    {
        var bare = tags.Where(t => !t.Contains('@')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();

        foreach (var tag in tags)
        {
            var atIndex = tag.IndexOf('@');
            if (atIndex < 0)
            {
                result.Add(tag);
                continue;
            }

            if (!bare.Contains(tag[..atIndex]))
                result.Add(tag);
        }

        return result;
    }

    /// <summary>
    /// Where two tags differ only by a DUB/MVO vs SUB marker, discard the SUB one.
    /// </summary>
    private static List<string> DropSubtitleDuplicates(List<string> tags)
    {
        var byStem = tags
            .GroupBy(StripReleaseMarkers, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var result = new List<string>();

        foreach (var group in byStem)
        {
            var members = group.ToList();
            if (members.Count == 1)
            {
                result.Add(members[0]);
                continue;
            }

            var nonSub = members.Where(t => !HasMarker(t, SubMarkers)).ToList();
            result.AddRange(nonSub.Count > 0 ? nonSub : members);
        }

        // Preserve original document order.
        return tags.Where(result.Contains).ToList();
    }

    private static string StripReleaseMarkers(string tag) => string.Join('_', Split(tag).Stem);

    private static bool HasMarker(string tag, string[] markers) =>
        Split(tag).Markers.Any(p => markers.Contains(p, StringComparer.OrdinalIgnoreCase));

    /// <summary>The tag's words, and the markers trailing them: "#Sub_Rosa_MVO" is "Sub Rosa" and "MVO".</summary>
    private static (string[] Stem, string[] Markers) Split(string tag)
    {
        var parts = tag.TrimStart('#').Split('_', StringSplitOptions.RemoveEmptyEntries);
        var stem = parts.Length;
        while (stem > 1 && (DubMarkers.Contains(parts[stem - 1], StringComparer.OrdinalIgnoreCase) ||
                            SubMarkers.Contains(parts[stem - 1], StringComparer.OrdinalIgnoreCase)))
            stem--;

        return (parts[..stem], parts[stem..]);
    }
}
