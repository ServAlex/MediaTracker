namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>A tag short enough for a full-width button, keeping its head and tail.</summary>
public static class TagLabel
{
	// Found by trying: at 35 the last character faded on a phone
	public const int MaxLength = 34;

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
