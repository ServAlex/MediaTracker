using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;


namespace MediaTracker.Ai.ReleaseParsing;

internal sealed record ValidationOutcome(ParsedRelease Value, IReadOnlyList<string> Warnings);

/// <summary>
/// Deterministic guardrails applied after the model responds:
/// 1. Tags must be a subset of the candidates we supplied — anything else is dropped.
/// 2. Names are normalized: trailing punctuation and season markers stripped, and a name that
///    spells out a tag, release marker included, becomes the tag's title.
/// 3. Every name must be *grounded* in the body text or a kept tag. A near-miss (the model
///    mistranscribed a tag) is snapped back to the tag's text rather than discarded.
/// 4. A name or tag spelling out the channel's name is the team's, not the title's, and is dropped
///    unless it is the only name.
/// 5. A name wholly contained in another name is a short form and is dropped.
/// 6. Candidate tags that abbreviate a surviving name are recovered if the model dropped them.
/// </summary>
internal static partial class ParsedReleaseValidator
{
	[GeneratedRegex(
		@"(?:[,\s]+\d+\s*(?:сезон|season|сезону)|[,\s]+(?:сезон|season)\s*\d+|\s+S\d{1,2}|[,\s]+\d+(?:st|nd|rd|th)\s+season)\s*$",
		RegexOptions.IgnoreCase | RegexOptions.Compiled)]
	private static partial Regex SeasonSuffix { get; }

	// "частина 2", "Part II", "cour 2".
	[GeneratedRegex(@"\b(?:частин[аи]|часть|part|cour)\s*(\d+|[IVXІХ]+)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
	private static partial Regex NumberAfterPart { get; }

	// "2 частина", "2-а частина", "2nd cour"; "друга частина" and "частина друга" only where they end
	// a phrase, as "друга частина історії" is an episode's name.
	[GeneratedRegex(
		@"\b(\d+)(?:-?[а-яіїє]{1,3}|st|nd|rd|th)?\s*(?:частин[аиі]|часть|part|cour)\b" +
		@"|\b(друг\w*|трет\w*|четверт\w*|п['’ʼ]?ят\w*|second|third|fourth|fifth)\s+(?:частин[аиі]|часть|part|cour)(?=\s*(?:$|[)\]\[(.,;:!?|/—–-]))" +
		@"|\b(?:частин[аи]|часть|part)\s+(друг\w*|трет\w*|четверт\w*|п['’ʼ]?ят\w*|second|third|fourth|fifth)(?=\s*(?:$|[)\]\[(.,;:!?|/—–-]))",
		RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Compiled)]
	private static partial Regex NumberBeforePart { get; }

	[GeneratedRegex(@"(?<=\p{Ll})(?=\p{Lu})|(?<=\p{Lu})(?=\p{Lu}\p{Ll})", RegexOptions.Compiled)]
	private static partial Regex CaseBoundary { get; }

	[GeneratedRegex(@"\s+", RegexOptions.Compiled)]
	private static partial Regex Whitespace { get; }

	private static readonly char[] TrailingPunctuation =
		['.', ',', '!', '?', ':', ';', '-', '–', '—', '…', '·', '|', '/', '\\', ' ', '\t'];

	private static readonly string[] ReleaseMarkers =
		["mvo", "dub", "sub", "даб", "дуб", "саб", "суб"];

	public static ValidationOutcome Validate(
		ReleaseParseResponse candidate,
		string bodyText,
		IReadOnlyList<string> candidateTags,
		string channelName)
	{
		var warnings = new List<string>();

		// --- Tags: subset of what we supplied, verbatim ---
		var allowed = candidateTags.ToHashSet(StringComparer.Ordinal);
		var keptTags = new List<string>();

		foreach (var tag in candidate.Tags)
		{
			if (allowed.Contains(tag))
				keptTags.Add(tag);
			else
				warnings.Add($"Dropped tag not present in candidates: '{tag}'");
		}

		// --- Names ---
		var haystack = Normalize(bodyText);
		var tagTitles = candidateTags.ToDictionary(t => t, TagToTitle, StringComparer.Ordinal);

		var names = new List<string>();

		foreach (var rawName in candidate.Names)
		{
			if (string.IsNullOrWhiteSpace(rawName))
			{
				warnings.Add("Dropped empty name.");
				continue;
			}

			var name = Tidy(rawName);
			if (name != rawName.Trim())
				warnings.Add($"Tidied name '{rawName}' to '{name}'.");

			// The body holds the tag verbatim, so the tag's own text would pass as grounded with
			// its marker still on: "Neko to Ryuu MVO" from #Neko_to_Ryuu_MVO.
			if (SpelledOutTag(name, candidateTags) is { } tag)
			{
				var title = TagToTitle(tag);
				warnings.Add($"Stripped tag metadata from name '{name}' to '{title}'.");
				name = title;
			}

			if (IsGrounded(name, haystack, tagTitles.Values))
			{
				names.Add(name);
				continue;
			}

			// The model may have mistranscribed a name — Ukrainian and Russian orthography
			// differ by a character or two and models conflate them. Snapping to the source
			// text repairs this; dropping it loses a real name. Tags are tried first because
			// their spelling is authoritative and the candidate set is tiny.
			var snapped = TrySnapToTag(name, tagTitles.Values) ?? TrySnapToBody(name, bodyText);
			if (snapped is not null)
			{
				names.Add(snapped);
				warnings.Add($"Snapped mistranscribed name '{name}' to source text '{snapped}'.");
				continue;
			}

			warnings.Add($"Dropped ungrounded name: '{name}'");
		}

		(names, keptTags) = DropChannel(names, keptTags, channelName, warnings);
		names = DropShortForms(names, warnings);
		names = SortByLanguagePriority(names, warnings);

		if (names.Count == 0)
			warnings.Add("No usable name survived validation.");

		// --- Tag recovery ---
		// A candidate tag whose text is contained in one of the names is unambiguously this
		// title's tag, whatever the model decided. Precision-safe: an unrelated tag (a channel
		// name, a generic #Озвучення) is never a substring of the title.
		keptTags = RecoverTitleTags(keptTags, candidateTags, names, warnings);

		// --- Season sanity ---
		var season = candidate.Season < 1 ? 1 : candidate.Season;
		if (season != candidate.Season)
			warnings.Add($"Season {candidate.Season} coerced to 1.");

		// --- Year: string on the wire, int in the domain ---
		int? year = null;
		if (candidate.Year is { } raw)
		{
			if (raw.Length == 4 &&
				int.TryParse(raw, CultureInfo.InvariantCulture, out var parsed) &&
				parsed is >= 1900 and <= 2100)
			{
				year = parsed;
			}
			else
			{
				warnings.Add($"Dropped implausible year: '{raw}'");
			}
		}

		return new ValidationOutcome(
			new ParsedRelease
			{
				Names = names,
				Season = season,
				Year = year,
				Tags = keptTags,
				Part = Part(bodyText)
			},
			warnings);
	}

	/// <summary>A second or later part the post names; the first part is the season itself.</summary>
	public static int? Part(string bodyText)
	{
		// A number after the word settles it: "Сезон 3 частина 2" is part 2, not 3.
		var after = NumberAfterPart.Matches(bodyText);
		var matches = after.Count > 0 ? after : NumberBeforePart.Matches(bodyText);
		return matches
			.Select(m => PartNumber(m.Groups.Values.Skip(1).First(g => g.Success).Value))
			.Where(n => n >= 2)
			.Cast<int?>()
			.FirstOrDefault();
	}

	private static int PartNumber(string text)
	{
		if (char.IsDigit(text[0])) return int.Parse(text, CultureInfo.InvariantCulture);

		var lower = text.ToLowerInvariant();
		if (lower.StartsWith("друг") || lower == "second") return 2;
		if (lower.StartsWith("трет") || lower == "third") return 3;
		if (lower.StartsWith("четверт") || lower == "fourth") return 4;
		if (lower.StartsWith('п') || lower == "fifth") return 5;

		// Roman, in Latin or the Cyrillic letters Ukrainian posts write it with.
		var digits = lower.Replace('і', 'i').Replace('х', 'x').Select(c => c switch { 'i' => 1, 'v' => 5, _ => 10 }).ToList();
		return digits.Select((d, i) => i + 1 < digits.Count && d < digits[i + 1] ? -d : d).Sum();
	}

	/// <summary>Strips a trailing season marker and trailing punctuation from a name.</summary>
	public static string Tidy(string name) =>
		SeasonSuffix.Replace(name.Trim(), string.Empty).TrimEnd(TrailingPunctuation);

	/// <summary>The tag whose whole text the name is, when that text holds more than the title.</summary>
	private static string? SpelledOutTag(string name, IEnumerable<string> candidateTags)
	{
		var form = Compact(name);

		return candidateTags.FirstOrDefault(tag =>
			Compact(tag.Split('@')[0]) == form && Compact(TagToTitle(tag)) != form);
	}

	private static string Compact(string value) => Normalize(value).Replace(" ", "");

	/// <summary>
	/// A post often names its team in the body ("«В лапках»") and its tags (#Влапках). Kept when it
	/// is the only name: a channel may be named after the one show it releases.
	/// </summary>
	private static (List<string> Names, List<string> Tags) DropChannel(
		List<string> names, List<string> tags, string channelName, List<string> warnings)
	{
		var channel = Compact(channelName);
		if (channel.Length == 0 || names.All(n => Compact(n) == channel)) return (names, tags);

		var keptNames = names.Where(n => Compact(n) != channel).ToList();
		var keptTags = tags.Where(t => Compact(TagToTitle(t)) != channel).ToList();
		foreach (var name in names.Except(keptNames)) warnings.Add($"Dropped the channel's name '{name}'.");
		foreach (var tag in tags.Except(keptTags)) warnings.Add($"Dropped the channel's tag '{tag}'.");

		return (keptNames, keptTags);
	}

	private static bool IsGrounded(string name, string haystack, IEnumerable<string> tagTitles)
	{
		var form = Normalize(name);
		if (form.Length == 0) return false;
		if (haystack.Contains(form, StringComparison.Ordinal)) return true;
		return tagTitles.Any(t => Normalize(t).Contains(form, StringComparison.Ordinal));
	}

	/// <summary>
	/// If an ungrounded name is within a small edit distance of a candidate tag's text, the
	/// model almost certainly meant that tag. Returns the tag's own spelling.
	/// </summary>
	private static string? TrySnapToTag(string name, IEnumerable<string> tagTitles)
	{
		var form = Normalize(name);
		if (form.Length < 4) return null;

		var tolerance = Math.Max(1, form.Length / 5);

		string? best = null;
		var bestDistance = int.MaxValue;

		foreach (var title in tagTitles)
		{
			var candidate = Normalize(title);
			if (candidate.Length == 0) continue;
			if (Math.Abs(candidate.Length - form.Length) > tolerance) continue;

			var distance = EditDistance(form, candidate, tolerance);
			if (distance <= tolerance && distance < bestDistance)
			{
				bestDistance = distance;
				best = title;
			}
		}

		return best;
	}

	/// <summary>
	/// As <see cref="TrySnapToTag"/>, but searching word-spans of the message body. The bar is
	/// higher than for tags — the body offers thousands of candidate spans rather than a
	/// handful, so a loose tolerance would start matching unrelated prose.
	/// </summary>
	private static string? TrySnapToBody(string name, string bodyText)
	{
		var form = Normalize(name);
		if (form.Length < 6) return null;

		var tolerance = Math.Max(1, form.Length / 6);
		var targetWords = form.Count(c => c == ' ') + 1;

		var words = bodyText
			.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
			.Where(w => !w.Contains("://", StringComparison.Ordinal) &&
						!w.Contains("t.me", StringComparison.OrdinalIgnoreCase))
			.ToArray();

		string? best = null;
		var bestDistance = int.MaxValue;

		for (var start = 0; start < words.Length; start++)
		{
			for (var length = Math.Max(1, targetWords - 1); length <= targetWords + 1; length++)
			{
				if (start + length > words.Length) continue;

				var span = string.Join(' ', words[start..(start + length)]);
				var candidate = Normalize(span);
				if (candidate.Length == 0) continue;
				if (Math.Abs(candidate.Length - form.Length) > tolerance) continue;

				var distance = EditDistance(form, candidate, tolerance);
				if (distance <= tolerance && distance < bestDistance)
				{
					bestDistance = distance;
					best = span;
				}
			}
		}

		return best?.Trim(TrailingPunctuation);
	}

	// Letters unique to one of the two Cyrillic orthographies we see.
	private const string UkrainianOnly = "їієґ";
	private const string RussianOnly = "ыэъё";

	/// <summary>
	/// Enforces the language priority (Ukrainian &gt; Russian &gt; English &gt; Japanese) as far
	/// as script allows. Cyrillic always precedes Latin, which covers the ukr/rus &gt; en/jp
	/// boundary outright; within Cyrillic, orthography-specific letters separate Ukrainian from
	/// Russian. English and Japanese romaji are not distinguishable by script, so names in the
	/// same bucket keep the model's relative order — this is a stable sort.
	/// </summary>
	private static List<string> SortByLanguagePriority(List<string> names, List<string> warnings)
	{
		if (names.Count < 2) return names;

		var sorted = names
			.Select((name, index) => (name, index, rank: LanguageRank(name)))
			.OrderBy(x => x.rank)
			.ThenBy(x => x.index)
			.Select(x => x.name)
			.ToList();

		if (!sorted.SequenceEqual(names, StringComparer.Ordinal))
			warnings.Add($"Reordered names by language priority: [{string.Join(", ", names)}] -> [{string.Join(", ", sorted)}]");

		return sorted;
	}

	private static int LanguageRank(string name)
	{
		var cyrillic = false;
		var ukrainian = false;
		var russian = false;

		foreach (var ch in name)
		{
			if (ch is >= '\u0400' and <= '\u04FF') cyrillic = true;

			var lower = char.ToLowerInvariant(ch);
			if (UkrainianOnly.Contains(lower)) ukrainian = true;
			else if (RussianOnly.Contains(lower)) russian = true;
		}

		if (!cyrillic) return 3;        // Latin: English or Japanese romaji, indistinguishable
		if (ukrainian) return 0;
		if (russian) return 2;
		return 1;                        // Cyrillic with no distinguishing letters
	}

	/// <summary>Levenshtein distance, abandoned early once it exceeds <paramref name="cutoff"/>.</summary>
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

	/// <summary>
	/// Drops any name wholly contained in another. Tags are frequently abbreviations, so
	/// "Детективи" alongside "Детективи в ці дні" is one name in two forms, not two names.
	/// The longest form wins; surviving order is preserved.
	/// </summary>
	private static List<string> DropShortForms(List<string> names, List<string> warnings)
	{
		var kept = new List<string>();

		foreach (var name in names.OrderByDescending(n => n.Length))
		{
			var form = Normalize(name);
			if (form.Length == 0) continue;

			if (kept.Any(k => Normalize(k).Contains(form, StringComparison.Ordinal)))
			{
				warnings.Add($"Dropped name that is a short form of another: '{name}'");
				continue;
			}

			kept.Add(name);
		}

		return names.Where(kept.Contains).ToList();
	}

	/// <summary>
	/// Re-adds candidate tags the model dropped whose text is contained in one of the names.
	/// Guarded by a minimum length so a very short tag can't match by accident.
	/// </summary>
	private static List<string> RecoverTitleTags(
		List<string> keptTags,
		IReadOnlyList<string> candidateTags,
		IReadOnlyList<string> names,
		List<string> warnings)
	{
		const int minimumLength = 4;

		var nameForms = names.Select(Normalize).Where(n => n.Length > 0).ToList();
		var recovered = new List<string>(keptTags);

		foreach (var tag in candidateTags)
		{
			if (recovered.Contains(tag, StringComparer.Ordinal)) continue;

			var form = NormalizeTag(tag);
			if (form.Length < minimumLength) continue;

			if (nameForms.Any(n => n.Contains(form, StringComparison.Ordinal)))
			{
				recovered.Add(tag);
				warnings.Add($"Recovered tag that abbreviates a title name: '{tag}'");
			}
		}

		return candidateTags.Where(recovered.Contains).ToList();
	}

	/// <summary>
	/// Turns a tag into the title text it stands for: "#Gaikotsu_Kishi_sama_..._2_MVO"
	/// becomes "Gaikotsu Kishi sama ...". Casing is taken from the tag itself.
	/// </summary>
	public static string TagToTitle(string tag)
	{
		var body = tag.TrimStart('#');
		var atIndex = body.IndexOf('@');
		if (atIndex >= 0) body = body[..atIndex];

		var parts = body.Split('_', StringSplitOptions.RemoveEmptyEntries).ToList();

		// Trailing release markers and season digits are tag metadata, not part of the title.
		while (parts.Count > 1)
		{
			var last = parts[^1];
			if (ReleaseMarkers.Contains(last, StringComparer.OrdinalIgnoreCase) ||
				last.All(char.IsDigit))
			{
				parts.RemoveAt(parts.Count - 1);
				continue;
			}

			break;
		}

		var joined = string.Join(' ', parts);
		joined = CaseBoundary.Replace(joined, " ");
		return Whitespace.Replace(joined, " ").Trim().TrimEnd(TrailingPunctuation);
	}

	/// <summary>Lowercase, strip punctuation and separators, collapse whitespace.</summary>
	public static string Normalize(string value)
	{
		var sb = new StringBuilder(value.Length);
		foreach (var ch in value)
		{
			if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
			else if (char.IsWhiteSpace(ch) || ch is '_' or '-') sb.Append(' ');
		}

		return Whitespace.Replace(sb.ToString(), " ").Trim();
	}

	/// <summary>"#WizardBarristersBenmashiCecil" -> "wizard barristers benmashi cecil".</summary>
	public static string NormalizeTag(string tag) => Normalize(TagToTitle(tag));
}
