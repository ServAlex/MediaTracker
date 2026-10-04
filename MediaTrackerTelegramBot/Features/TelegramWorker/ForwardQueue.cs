namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// What the forward lane is doing, kept apart from it: the lane lives inside the worker, while
/// /queue is handled in a scope of its own and can only reach a singleton.
/// </summary>
public sealed class ForwardQueue
{
	private int waiting;
	private int handling;
	private int handled;
	private int failed;

	public int Waiting => Volatile.Read(ref waiting);
	public bool Handling => Volatile.Read(ref handling) > 0;

	/// <summary>Since the bot started, the failed ones included.</summary>
	public int Handled => Volatile.Read(ref handled);

	public int Failed => Volatile.Read(ref failed);

	public void Queued() => Interlocked.Increment(ref waiting);

	public void NotQueued() => Interlocked.Decrement(ref waiting);

	public void Started()
	{
		Interlocked.Decrement(ref waiting);
		Interlocked.Increment(ref handling);
	}

	public void Finished(bool succeeded)
	{
		Interlocked.Decrement(ref handling);
		Interlocked.Increment(ref handled);
		if (!succeeded) Interlocked.Increment(ref failed);
	}
}
