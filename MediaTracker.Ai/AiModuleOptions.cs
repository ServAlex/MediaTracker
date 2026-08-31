using System.ComponentModel.DataAnnotations;

namespace MediaTracker.Ai;

/// <summary>
/// Configuration for the AI module. Bind from the "Ai" configuration section, or configure
/// inline via <c>AddAiModule(options =&gt; ...)</c>.
/// </summary>
public sealed class AiModuleOptions
{
    public const string SectionName = "Ai";

    /// <summary>
    /// OpenRouter API key. Inject from a Compose <c>.env</c> in development and a Kubernetes
    /// Secret in production — never from appsettings or the image.
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Primary model slug, e.g. <c>nvidia/nemotron-3-super-120b-a12b:free</c>.</summary>
    [Required(AllowEmptyStrings = false)]
    public string Model { get; set; } = string.Empty;

    /// <summary>
    /// Optional models OpenRouter falls back to when the primary is unavailable or rate limited.
    /// You are billed for whichever model actually ran, so keep the tiers comparable.
    /// </summary>
    public IList<string> FallbackModels { get; set; } = [];

    public Uri BaseUrl { get; set; } = new("https://openrouter.ai/api/v1");

    /// <summary>Sent as <c>HTTP-Referer</c>, for attribution in the OpenRouter dashboard.</summary>
    public string? Referer { get; set; }

    /// <summary>Sent as <c>X-Title</c>, for attribution in the OpenRouter dashboard.</summary>
    public string? Title { get; set; } = "MediaTracker";

    /// <summary>Per-request network timeout. LLM calls are slow; the default is generous.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Request starts are spaced to stay under this rate. Free models share one
    /// <c>free-models-per-min</c> budget across the whole account, so this is applied by a single
    /// shared gate rather than per model. Set to 0 to disable throttling.
    /// </summary>
    [Range(0, 6000)]
    public int RequestsPerMinute { get; set; } = 12;

    /// <summary>How many times to retry an HTTP 429 before giving up.</summary>
    [Range(0, 10)]
    public int MaxRateLimitRetries { get; set; } = 4;

    /// <summary>
    /// How many times to retry an upstream provider failure — OpenRouter returning HTTP 200 with
    /// an <c>error</c> body or no choices.
    /// </summary>
    /// <remarks>
    /// Worth retrying because OpenRouter routes across a pool of providers and the next attempt
    /// usually lands somewhere healthy. Kept low: if every provider for a model is failing,
    /// retrying harder does not help.
    /// </remarks>
    [Range(0, 5)]
    public int MaxUpstreamRetries { get; set; } = 3;

    /// <summary>
    /// Sends <c>provider: { require_parameters: true }</c>, restricting routing to endpoints that
    /// support every parameter in the request.
    /// <para>
    /// Leave this <c>false</c> for <c>:free</c> slugs. A free slug is pinned to one sponsored
    /// endpoint, so a single unsupported parameter leaves zero candidates and every call fails
    /// with <c>HTTP 404 — No endpoints found that can handle the requested parameters</c>.
    /// OpenRouter already applies <c>response_format</c> as a soft routing preference by default,
    /// so little is lost. Turn it on for paid slugs with several endpoints.
    /// </para>
    /// </summary>
    public bool RequireStructuredOutputProvider { get; set; }

    /// <summary>
    /// Sends <c>reasoning: { enabled: false }</c>. Recommended: in-band thinking traces slow
    /// extraction down and can corrupt the JSON payload.
    /// </summary>
    public bool DisableReasoning { get; set; } = true;
}
