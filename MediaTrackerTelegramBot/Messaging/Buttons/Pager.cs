using MediaTrackerTelegramBot.Messaging.Callbacks;
namespace MediaTrackerTelegramBot.Messaging.Buttons;

/// <summary>The |&lt; &lt; i/n &gt; &gt;| row under a message that steps through a list.</summary>
public static class Pager
{
	// Telegram rejects an empty button label and trims a space, so a disabled slot holds a
	// braille blank to keep the row's positions.
	private const string Blank = "⠀";

	public static (string Text, ReplyData Data) Empty => (Blank, new NoopData());

	/// <param name="at">Zero-based position of what is shown.</param>
	/// <param name="target">The button data that shows another position.</param>
	public static List<(string Text, ReplyData Data)> Row(int at, int count, Func<int, ReplyData> target)
	{
		var back = at > 0;
		var forward = at < count - 1;

		return
		[
			Step("|<", back, () => target(0)),
			Step("<", back, () => target(at - 1)),
			($"{at + 1}/{count}", new NoopData()),
			Step(">", forward, () => target(at + 1)),
			Step(">|", forward, () => target(count - 1))
		];
	}

	private static (string Text, ReplyData Data) Step(string label, bool available, Func<ReplyData> target) =>
		available ? (label, target()) : Empty;
}
