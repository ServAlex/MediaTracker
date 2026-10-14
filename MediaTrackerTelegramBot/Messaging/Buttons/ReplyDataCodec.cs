using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Entities;

namespace MediaTrackerTelegramBot.Messaging.Buttons;

/// <summary>
/// Turns a <see cref="ReplyData"/> into Telegram callback_data and back. Each variant
/// writes and reads its own values, so nothing here inspects a type. Payloads too large
/// for a button go to <see cref="CallbackDataCache"/> as JSON instead.
/// </summary>
public static class ReplyDataCodec
{
	private const int MaxCallbackDataBytes = 64;
	private const char Separator = ':';
	private const string ReferencePrefix = "r";

	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { ReplyDataFormat.Polymorphism } }
	};

	/// <summary>
	/// Encodes into valid callback_data, queueing a cache row when it will not fit. The
	/// caller saves, so a whole keyboard costs one round trip.
	/// </summary>
	public static string Encode(ReplyData data, BotContext db)
	{
		var inline = string.Join(Separator, [data.Tag, .. data.Values]);
		if (Encoding.UTF8.GetByteCount(inline) <= MaxCallbackDataBytes) return inline;

		var entry = new CallbackDataCache
		{
			Id = Guid.NewGuid(),
			Payload = JsonSerializer.Serialize(data, JsonOptions),
			ExpiresAt = DateTime.UtcNow.AddDays(2) // callback buttons don't live forever
		};
		db.CallbackDataCache.Add(entry);

		return $"{ReferencePrefix}{Separator}{entry.Id:N}";
	}

	/// <summary>
	/// Null means the button is stale, tampered with, or from a shape this version no
	/// longer reads.
	/// </summary>
	public static async Task<ReplyData?> DecodeAsync(string data, BotContext db)
	{
		var parts = data.Split(Separator);

		if (parts is [ReferencePrefix, var reference])
			return Guid.TryParseExact(reference, "N", out var id) ? await FromCacheAsync(id, db) : null;

		// The variant splits its own values, so one that ends in free text can stop early.
		var tagged = data.Split(Separator, 2);

		return ReplyDataFormat.Parse(tagged[0], tagged.Length > 1 ? tagged[1] : "");
	}

	private static async Task<ReplyData?> FromCacheAsync(Guid id, BotContext db)
	{
		var entry = await db.CallbackDataCache.FindAsync(id);
		if (entry is null || entry.ExpiresAt < DateTime.UtcNow) return null;

		try
		{
			return JsonSerializer.Deserialize<ReplyData>(entry.Payload, JsonOptions);
		}
		catch (JsonException)
		{
			return null;
		}
	}
}
