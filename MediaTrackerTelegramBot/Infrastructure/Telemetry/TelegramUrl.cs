using System.Text.RegularExpressions;

namespace MediaTrackerTelegramBot.Infrastructure.Telemetry;

/// <summary>
/// The Bot API carries the access token in the path — <c>/bot&lt;token&gt;/method</c> — so any
/// recorded Telegram URL has to lose it first.
/// </summary>
public static partial class TelegramUrl
{
	public static string Redact(string url) => Token().Replace(url, "/bot<redacted>/");

	[GeneratedRegex(@"/bot[^/]+/")]
	private static partial Regex Token();
}
