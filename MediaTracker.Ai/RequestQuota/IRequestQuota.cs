namespace MediaTracker.Ai.RequestQuota;

/// <summary>How many of the account's free-model requests are left today.</summary>
public interface IRequestQuota
{
	/// <summary><see langword="null"/> when the provider does not report a daily free-model quota.</summary>
	Task<DailyRequests?> GetAsync(CancellationToken cancellationToken = default);
}

public sealed record DailyRequests(int Used, int Limit, int Remaining, DateTimeOffset ResetsAt);
