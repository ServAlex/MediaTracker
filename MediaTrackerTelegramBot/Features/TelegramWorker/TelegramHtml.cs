namespace MediaTrackerTelegramBot.Features.TelegramWorker;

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
}
