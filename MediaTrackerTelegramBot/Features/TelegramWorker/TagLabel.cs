namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>A tag short enough for a full-width button, keeping its head and tail.</summary>
public static class TagLabel
{
	// Found by trying: "Search " and 25 more nearly filled a full-width button on a phone
	public const int MaxLength = 35;

	private const string Gap = "...";

	/// <summary>"#0123456789" at 10 is "#01234...9": three times as much head as tail.</summary>
	public static string Shorten(string tag, int maxLength = MaxLength)
	{
		if (tag.Length <= maxLength) return tag;

		var kept = maxLength - Gap.Length;
		var tail = kept / 4;

		return $"{tag[..(kept - tail)]}{Gap}{tag[^tail..]}";
	}
}
