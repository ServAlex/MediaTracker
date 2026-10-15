namespace MediaTrackerTelegramBot.Messaging;

/// <summary>
/// Escaping for messages sent with <see cref="Telegram.Bot.Types.Enums.ParseMode.Html"/>.
/// Telegram names only these three, and doing it by hand keeps Cyrillic out of entities,
/// which WebUtility.HtmlEncode does not guarantee.
/// </summary>
public static class TelegramHtml
{
	public static string Escape(string? text) => text is null
		? ""
		: text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

	/// <summary>
	/// <see cref="Escape"/>, and a word joiner before each dot so Telegram does not link a name
	/// that reads as a domain, such as a source named after its site.
	/// </summary>
	public static string Unlinked(string? text) => Escape(text).Replace(".", "\u2060.");
}
