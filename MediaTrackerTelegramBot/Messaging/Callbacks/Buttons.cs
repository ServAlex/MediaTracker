using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Messaging.Callbacks;

/// <summary>Deletes the message it is pressed under.</summary>
[ButtonTag("cls")]
public record CloseMessageData : ReplyData
{
	public override string[] Values => [];

	public static ReplyData Parse(string rest) => new CloseMessageData();
}

/// <summary>A button that only holds its place in the row, or shows the page count.</summary>
[ButtonTag("x")]
public record NoopData : ReplyData
{
	public override string[] Values => [];

	public static ReplyData Parse(string rest) => new NoopData();
}
