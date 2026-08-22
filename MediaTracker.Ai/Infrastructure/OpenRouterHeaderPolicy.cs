using System.ClientModel.Primitives;

namespace MediaTracker.Ai.Infrastructure;

/// <summary>
/// Adds OpenRouter attribution headers. Registered at <see cref="PipelinePosition.PerCall"/> so
/// they are applied once per request rather than on every retry attempt.
/// </summary>
internal sealed class OpenRouterHeaderPolicy(IReadOnlyDictionary<string, string> headers) : PipelinePolicy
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
        foreach (var (key, value) in headers)
            message.Request?.Headers.Set(key, value);
    }
}
