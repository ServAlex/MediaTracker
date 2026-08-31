using System.ClientModel.Primitives;
using System.Text.Json;

namespace MediaTracker.Ai.Infrastructure;

/// <summary>
/// Turns OpenRouter's HTTP-200 failures into real exceptions before the SDK tries to read them
/// as completions.
/// </summary>
/// <remarks>
/// <para>
/// OpenRouter reports some provider failures with a 200 status and a body containing <c>error</c>
/// and no <c>choices</c>. Every layer above treats that as success: the OpenAI SDK deserializes it
/// into a <c>ChatCompletion</c> with an empty choice list, and Microsoft.Extensions.AI then reads
/// <c>Role</c>, which indexes <c>Choices[0]</c>. The result is
/// <c>ArgumentOutOfRangeException(index)</c> from inside the mapper — no status code to retry on,
/// no message describing what actually went wrong.
/// </para>
/// <para>
/// Checking the body here is the only place with both the raw JSON and a way to fail loudly.
/// </para>
/// </remarks>
internal sealed class OpenRouterResponsePolicy : PipelinePolicy
{
    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int index)
    {
        if (index < pipeline.Count - 1) pipeline[index + 1].Process(message, pipeline, index + 1);
        Validate(message);
    }

    public override async ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int index)
    {
        if (index < pipeline.Count - 1) await pipeline[index + 1].ProcessAsync(message, pipeline, index + 1);
        Validate(message);
    }

    private static void Validate(PipelineMessage message)
    {
        var response = message.Response;

        // Real HTTP errors already carry a status the retry logic understands; leave them alone.
        if (response is null || response.IsError) return;

        // Streaming responses have no buffered body to inspect, and are read incrementally anyway.
        if (!message.BufferResponse) return;

        var content = response.Content;
        if (content is null || content.ToMemory().IsEmpty) return;

        JsonElement root;
        try
        {
            root = JsonDocument.Parse(content.ToMemory()).RootElement;
        }
        catch (JsonException)
        {
            // Not JSON, or not JSON we understand — not this policy's problem.
            return;
        }

        if (root.ValueKind != JsonValueKind.Object) return;

        if (root.TryGetProperty("error", out var error))
        {
            var detail = error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var m)
                ? m.GetString()
                : error.ToString();

            throw new OpenRouterUpstreamException($"OpenRouter returned an error with HTTP 200: {detail}");
        }

        // A completion with no choices is the same failure wearing a different shape: some
        // providers return an empty array rather than an error object.
        if (!root.TryGetProperty("choices", out var choices) ||
            choices.ValueKind != JsonValueKind.Array ||
            choices.GetArrayLength() == 0)
        {
            throw new OpenRouterUpstreamException("OpenRouter returned a completion with no choices.");
        }
    }
}
