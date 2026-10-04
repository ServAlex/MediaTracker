using System.Diagnostics;

namespace MediaTracker.Ai;

/// <summary>
/// Spans the module emits: one per operation, and one for each wait on the rate limit — which
/// otherwise shows up in a trace as unexplained time between the operation and its HTTP call.
/// A host that traces adds <see cref="ActivitySourceName"/> to its tracer.
/// </summary>
public static class AiTelemetry
{
    public const string ActivitySourceName = "MediaTracker.Ai";

    internal static readonly ActivitySource Activities = new(ActivitySourceName);
}
