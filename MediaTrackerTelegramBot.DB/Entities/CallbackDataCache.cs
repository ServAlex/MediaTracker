namespace MediaTrackerTelegramBot.DB.Entities;

/// <summary>
/// Overflow store for ReplyData payloads too large to fit inline in Telegram's
/// 64-byte callback_data limit. Referenced from callback_data by Id only.
/// </summary>
public class CallbackDataCache
{
	public Guid Id { get; set; }
	public required string Payload { get; set; } // full JSON of the ReplyData
	public DateTime ExpiresAt { get; set; }
}