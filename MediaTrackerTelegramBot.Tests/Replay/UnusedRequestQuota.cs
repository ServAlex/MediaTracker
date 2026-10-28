using MediaTracker.Ai.RequestQuota;

namespace MediaTrackerTelegramBot.Tests.Replay;

/// <summary>Stands in for OpenRouter, which no fixture asks for its quota.</summary>
public sealed class UnusedRequestQuota : IRequestQuota
{
	public Task<DailyRequests?> GetAsync(CancellationToken cancellationToken = default) =>
		throw new InvalidOperationException("No fixture records OpenRouter's quota.");
}
