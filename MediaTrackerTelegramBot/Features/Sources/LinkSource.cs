using MediaTrackerContracts.TitleSources;

namespace MediaTrackerTelegramBot.Features.Sources;

/// <summary>
/// A link given by hand as a title's source: nothing is read from it, the site names it. A
/// Telegram post keeps its channel, so a later forward from there moves the source on.
/// </summary>
public static class LinkSource
{
	public static CreateTitleSourceDto? From(string? text, DateTime at)
	{
		if (Link(text) is not { } link) return null;

		var site = link.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? link.Host[4..] : link.Host;
		var (name, channel) = Channel(site, link) is { } telegram ? (telegram, telegram) : (site, site);

		return new CreateTitleSourceDto(link.AbsoluteUri, name, channel, 1, null, at, [], [], [], null);
	}

	/// <summary>The first word that is a web address, with or without its scheme.</summary>
	private static Uri? Link(string? text) =>
		(text ?? "")
		.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
		.Select(word => Web(word) ?? Web($"https://{word}"))
		.FirstOrDefault(link => link is not null);

	private static Uri? Web(string candidate) =>
		Uri.TryCreate(candidate, UriKind.Absolute, out var link)
		&& link.Scheme is "http" or "https"
		&& link.Host.Contains('.')
			? link
			: null;

	/// <summary>
	/// The channel of a <c>t.me/&lt;username&gt;/&lt;id&gt;</c> or <c>t.me/c/&lt;id&gt;/&lt;post&gt;</c> post,
	/// as a forward from it would record it.
	/// </summary>
	private static string? Channel(string site, Uri link)
	{
		if (site is not ("t.me" or "telegram.me")) return null;

		return link.AbsolutePath.Trim('/').Split('/') switch
		{
			["c", var id, var post] when long.TryParse(id, out _) && int.TryParse(post, out _) => $"-100{id}",
			[var username, var post] when int.TryParse(post, out _) => username,
			_ => null
		};
	}
}
