using System.ClientModel;
using System.ClientModel.Primitives;
using System.Globalization;
using System.Text.Json.Nodes;

namespace MediaTracker.Ai.Infrastructure;

/// <summary>
/// Injects OpenRouter-only body fields (<c>provider</c>, <c>reasoning</c>, <c>models</c>) into the
/// outgoing chat-completion request by rewriting its serialized JSON.
/// </summary>
/// <remarks>
/// <para>
/// The obvious alternative is <c>ChatCompletionOptions.Patch</c>, but System.ClientModel marks
/// <c>JsonPatch</c> <c>[Experimental("SCME0001")]</c> — usable only behind a suppression, and
/// subject to removal. This policy produces the identical wire format using stable API only.
/// </para>
/// <para>
/// Costs one JSON parse and re-serialize per request, which is nothing next to an LLM round trip.
/// </para>
/// </remarks>
internal sealed class OpenRouterBodyPolicy(JsonObject fields) : PipelinePolicy
{
    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int index)
    {
        Apply(message);
        if (index < pipeline.Count - 1) pipeline[index + 1].Process(message, pipeline, index + 1);
    }

    public override async ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int index)
    {
        Apply(message);
        if (index < pipeline.Count - 1) await pipeline[index + 1].ProcessAsync(message, pipeline, index + 1);
    }

    private void Apply(PipelineMessage message)
    {
        if (fields.Count == 0) return;

        var request = message.Request;
        if (request?.Content is null) return;
        if (!string.Equals(request.Method, "POST", StringComparison.OrdinalIgnoreCase)) return;

        using var buffer = new MemoryStream();
        request.Content.WriteTo(buffer);
        buffer.Position = 0;

        // A non-object body (or anything unparseable) is not a chat completion — leave it alone.
        if (JsonNode.Parse(buffer) is not JsonObject body) return;

        foreach (var (key, value) in fields)
            body[key] = value?.DeepClone();

        var rewritten = BinaryData.FromString(body.ToJsonString());
        request.Content = BinaryContent.Create(rewritten);

        // The body changed length. Most transports recompute this at send time, but if a
        // Content-Length was already set, a stale value would truncate the request.
        if (request.Headers.TryGetValue("Content-Length", out _))
        {
            request.Headers.Set(
                "Content-Length",
                rewritten.ToMemory().Length.ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>Builds the field set once, from module options.</summary>
    public static JsonObject BuildFields(AiModuleOptions options)
    {
        var fields = new JsonObject();

        // Restricts routing to endpoints supporting every parameter in the request. Leave off
        // for :free slugs — see AiModuleOptions for why it produces a blanket 404 there.
        if (options.RequireStructuredOutputProvider)
            fields["provider"] = new JsonObject { ["require_parameters"] = true };

        if (options.DisableReasoning)
            fields["reasoning"] = new JsonObject { ["enabled"] = false };

        if (options.FallbackModels.Count > 0)
        {
            var models = new JsonArray { options.Model };
            foreach (var fallback in options.FallbackModels) models.Add(fallback);
            fields["models"] = models;
        }

        return fields;
    }
}
