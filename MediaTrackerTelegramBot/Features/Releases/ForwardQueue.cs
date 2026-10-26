using System.Threading.Channels;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace MediaTrackerTelegramBot.Features.Releases;

/// <summary>
/// The forwards waiting for the lane, and what it is doing, kept apart from it: the lane lives
/// inside the worker, while /queue and /dropAll are handled in a scope of their own and can only
/// reach a singleton.
/// </summary>
public sealed class ForwardQueue
{
	// Read by one loop, but not created as single-reader: that variant cannot count what is left,
	// and /dropAll reads it too.
	private readonly Channel<(ITelegramBotClient Client, Update Update, long Queued)> _forwards =
		Channel.CreateUnbounded<(ITelegramBotClient, Update, long)>();

	private int _handling;
	private int _handled;
	private int _failed;

	public ChannelWriter<(ITelegramBotClient Client, Update Update, long Queued)> Writer => _forwards.Writer;
	public ChannelReader<(ITelegramBotClient Client, Update Update, long Queued)> Reader => _forwards.Reader;

	public int Waiting => _forwards.Reader.Count;
	public bool Handling => Volatile.Read(ref _handling) > 0;

	/// <summary>Since the bot started, the failed ones included.</summary>
	public int Handled => Volatile.Read(ref _handled);

	public int Failed => Volatile.Read(ref _failed);

	public void Started() => Interlocked.Increment(ref _handling);

	public void Finished(bool succeeded)
	{
		Interlocked.Decrement(ref _handling);
		Interlocked.Increment(ref _handled);
		if (!succeeded) Interlocked.Increment(ref _failed);
	}

	/// <summary>Empties the queue; the forward already running is left to finish.</summary>
	/// <returns>How many were dropped.</returns>
	public int Drop()
	{
		var dropped = 0;
		while (_forwards.Reader.TryRead(out _)) dropped++;
		return dropped;
	}
}
