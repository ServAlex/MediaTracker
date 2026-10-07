namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>A tag short enough for a full-width button, keeping its head and tail.</summary>
public static class TagLabel
{
	// Found by trying: what a phone shows in a full-width button after "Search "
	public const int MaxLength = 25;

	private const string Gap = "...";

	/// <summary>"#0123456789" at 10 is "#0123...89": twice as much head as tail.</summary>
	public static string Shorten(string tag, int maxLength = MaxLength)
	{
		if (tag.Length <= maxLength) return tag;

		var kept = maxLength - Gap.Length;
		var tail = kept / 3;

		return $"{tag[..(kept - tail)]}{Gap}{tag[^tail..]}";
	}
}
