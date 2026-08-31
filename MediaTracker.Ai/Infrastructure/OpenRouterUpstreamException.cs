namespace MediaTracker.Ai.Infrastructure;

/// <summary>
/// Thrown when OpenRouter returns a syntactically valid response that carries no completion —
/// typically a provider-side failure reported as HTTP 200 with an <c>error</c> body.
/// </summary>
/// <remarks>
/// A distinct type because these are <b>transient</b>: the same request routed to a different
/// provider usually succeeds. Without it the condition surfaces from deep inside the OpenAI SDK as
/// <c>ArgumentOutOfRangeException(index)</c> — the mapper reading <c>Choices[0]</c> of an empty
/// list — which is neither retryable nor diagnosable.
/// </remarks>
public sealed class OpenRouterUpstreamException(string message) : Exception(message);
