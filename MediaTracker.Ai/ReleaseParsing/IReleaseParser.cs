namespace MediaTracker.Ai.ReleaseParsing;

/// <summary>
/// Extracts structured metadata from a raw Telegram channel post about a release.
/// </summary>
/// <remarks>
/// Deliberately domain-shaped rather than LLM-shaped. Callers pass a message and receive a
/// record; the prompt, schema, model slug, rate limiting and post-validation are all internal,
/// so swapping models or providers never touches a call site.
/// </remarks>
public interface IReleaseParser
{
    /// <summary>
    /// Parses a channel post. Returns <c>null</c> when the message yields no usable title —
    /// a caller should treat that as "not a release post" rather than as an error.
    /// </summary>
    Task<ParsedRelease?> ParseAsync(string channelName, string text, CancellationToken cancellationToken = default);
}
