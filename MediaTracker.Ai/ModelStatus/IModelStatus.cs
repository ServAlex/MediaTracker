namespace MediaTracker.Ai.ModelStatus;

/// <summary>Whether the providers serving a model are up, as the router sees them.</summary>
public interface IModelStatus
{
	/// <summary><see langword="null"/> when the router does not know the model.</summary>
	Task<IReadOnlyList<ModelEndpoint>?> GetAsync(string model, CancellationToken cancellationToken = default);
}

/// <summary>One provider serving the model. Uptimes are percentages, absent while it has no traffic to measure.</summary>
/// <param name="Status">0 when the router routes to it normally.</param>
public sealed record ModelEndpoint(
	string Provider, int Status, double? UptimeLast5Minutes, double? UptimeLast30Minutes, double? UptimeLastDay, TimeSpan? MedianLatency);
