using System.Buffers.Text;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// A Guid in 22 characters instead of 32, for buttons that carry two ids and still have to
/// fit Telegram's 64 bytes. URL-safe base64 without padding, so it never contains the
/// codec's ':' separator.
/// </summary>
public static class ShortId
{
	public static string Write(Guid id) => Base64Url.EncodeToString(id.ToByteArray());

	public static Guid? Read(string raw)
	{
		// Validated first: decoding throws on a character outside the alphabet rather than failing.
		if (raw.Length != 22 || !Base64Url.IsValid(raw, out var length) || length != 16) return null;

		Span<byte> bytes = stackalloc byte[16];
		Base64Url.DecodeFromChars(raw, bytes);
		return new Guid(bytes);
	}
}
