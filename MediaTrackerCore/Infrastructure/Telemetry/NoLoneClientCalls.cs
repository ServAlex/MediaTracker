using System.Diagnostics;
using OpenTelemetry.Trace;

namespace MediaTrackerCore.Infrastructure.Telemetry;

/// <summary>
/// Drops an outgoing call — SQL or HTTP — that would start a trace of its own. Inside a request
/// or a job it is a step worth seeing; alone it is the job processor's idle polling, every minute.
/// </summary>
/// <remarks>For the root of a trace only; wrapped in a <see cref="ParentBasedSampler"/>, a step follows its parent.</remarks>
public sealed class NoLoneClientCalls : Sampler
{
    public override SamplingResult ShouldSample(in SamplingParameters parameters) =>
        new(parameters.Kind == ActivityKind.Client ? SamplingDecision.Drop : SamplingDecision.RecordAndSample);
}
