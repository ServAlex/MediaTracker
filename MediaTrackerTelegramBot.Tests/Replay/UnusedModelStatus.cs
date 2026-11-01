using MediaTracker.Ai.ModelStatus;

namespace MediaTrackerTelegramBot.Tests.Replay;

/// <summary>Stands in for OpenRouter, which no fixture asks about its models.</summary>
public sealed class UnusedModelStatus : IModelStatus
{
	public Task<IReadOnlyList<ModelEndpoint>?> GetAsync(string model, CancellationToken cancellationToken = default) =>
		throw new InvalidOperationException("No fixture records OpenRouter's models.");
}
