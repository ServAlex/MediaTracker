using System.Diagnostics;
using OpenTelemetry.Trace;

namespace MediaTrackerTelegramBot.Infrastructure.Telemetry;

/// <summary>
/// Drops an outgoing call — SQL or HTTP — that would start a trace of its own. Inside an update it
/// is a step worth seeing; alone it is the 30-second long poll to Telegram, or the cache sweeper.
/// </summary>
/// <remarks>
/// For the root of a trace only; wrapped in a <see cref="ParentBasedSampler"/>, a step follows its
/// parent. Core has the same rule — two hosts, no shared project to keep one copy in.
/// </remarks>
public sealed class NoLoneClientCalls : Sampler
{
	public override SamplingResult ShouldSample(in SamplingParameters parameters) =>
		new(parameters.Kind == ActivityKind.Client ? SamplingDecision.Drop : SamplingDecision.RecordAndSample);
}
