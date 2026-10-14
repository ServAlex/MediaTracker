namespace MediaTrackerTelegramBot.Messaging.Buttons;

/// <summary>
/// The short name a <see cref="ReplyData"/> variant goes by in callback_data and in the cache.
/// Never changed once buttons carrying it are out: a button whose tag is gone answers "expired".
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ButtonTagAttribute(string tag) : Attribute
{
	public string Tag { get; } = tag;
}
