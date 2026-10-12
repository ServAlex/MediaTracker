namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// What the forward lane is doing, kept apart from it: the lane lives inside the worker, while
/// /queue is handled in a scope of its own and can only reach a singleton.
/// </summary>
public sealed class ForwardQueue
{
	private int _waiting;
	private int _handling;
	private int _handled;
	private int _failed;

	public int Waiting => Volatile.Read(ref _waiting);
	public bool Handling => Volatile.Read(ref _handling) > 0;

	/// <summary>Since the bot started, the failed ones included.</summary>
	public int Handled => Volatile.Read(ref _handled);

	public int Failed => Volatile.Read(ref _failed);

	public void Queued() => Interlocked.Increment(ref _waiting);

	public void NotQueued() => Interlocked.Decrement(ref _waiting);

	public void Started()
	{
		Interlocked.Decrement(ref _waiting);
		Interlocked.Increment(ref _handling);
	}

	public void Finished(bool succeeded)
	{
		Interlocked.Decrement(ref _handling);
		Interlocked.Increment(ref _handled);
		if (!succeeded) Interlocked.Increment(ref _failed);
	}
}
