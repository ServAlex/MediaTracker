using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.DB.Entities;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public static class ReplyDataCodec
{
    private const char Separator = ':';
    private const string RefPrefix = "r";

    private static readonly Dictionary<string, Type> DiscriminatorToType = new();
    private static readonly Dictionary<Type, string> TypeToDiscriminator = new();

    static ReplyDataCodec()
    {
        // Reuses the JsonDerivedType attributes declared on ReplyData —
        // one place to register a new variant, not two.
        foreach (var attr in typeof(ReplyData).GetCustomAttributes<JsonDerivedTypeAttribute>())
        {
            var discriminator = (string)attr.TypeDiscriminator!;
            DiscriminatorToType[discriminator] = attr.DerivedType;
            TypeToDiscriminator[attr.DerivedType] = discriminator;
        }
    }

    /// <summary>
    /// Encodes a ReplyData into valid Telegram callback_data. Encodes inline when it fits
    /// in 64 bytes; otherwise queues a CallbackDataCache row and returns a short reference
    /// to it. The caller saves, so a whole keyboard costs one round trip.
    /// </summary>
    public static string Encode(ReplyData data, BotContext db)
    {
        var inline = TryEncodeInline(data);
        if (inline is not null)
            return inline;

        var entry = new CallbackDataCache
        {
            Id = Guid.NewGuid(),
            Payload = JsonSerializer.Serialize(data, JsonOptions),
            ExpiresAt = DateTime.UtcNow.AddDays(2) // callback buttons don't live forever
        };
        db.CallbackDataCache.Add(entry);

        return $"{RefPrefix}{Separator}{entry.Id:N}";
    }

    /// <summary>
    /// Decodes callback_data produced by Encode, transparently resolving
    /// either the inline or the cached-reference form.
    /// </summary>
    public static async Task<ReplyData?> DecodeAsync(string s, BotContext db)
    {
        var parts = s.Split(Separator);

        if (parts is not [RefPrefix, _]) return TryDecodeInline(parts);
        
        if (!Guid.TryParseExact(parts[1], "N", out var id))
            return null;

        var entry = await db.CallbackDataCache.FindAsync(id);
        if (entry is null || entry.ExpiresAt < DateTime.UtcNow)
            return null; // expired, or the button is stale/tampered

        return JsonSerializer.Deserialize<ReplyData>(entry.Payload, JsonOptions);
    }

    private static readonly JsonSerializerOptions JsonOptions = new();

    private static string? TryEncodeInline(ReplyData data)
    {
        var type = data.GetType();
        var ctor = type.GetConstructors().Single();
        var parts = new List<string> { TypeToDiscriminator[type] };
        parts.AddRange(
            ctor
                .GetParameters()
                .Select(param => type.GetProperty(param.Name!, BindingFlags.Public | BindingFlags.Instance)!)
                .Select(prop => FormatValue(prop.GetValue(data))));

        // A value containing the separator would come back as two parts, so it goes to the
        // cache instead, where the payload is JSON.
        if (parts.Skip(1).Any(p => p.Contains(Separator)))
            return null;

        var result = string.Join(Separator, parts);
        return Encoding.UTF8.GetByteCount(result) <= 64 ? result : null;
    }

    private static ReplyData? TryDecodeInline(string[] parts)
    {
        if (parts.Length == 0 || !DiscriminatorToType.TryGetValue(parts[0], out var type))
            return null;

        var ctor = type.GetConstructors().Single();
        var ctorParams = ctor.GetParameters();
        if (ctorParams.Length != parts.Length - 1)
            return null;

        try
        {
            var args = new object?[ctorParams.Length];
            for (var i = 0; i < ctorParams.Length; i++)
                args[i] = ParseValue(parts[i + 1], ctorParams[i].ParameterType);

            return (ReplyData)ctor.Invoke(args);
        }
        catch
        {
            // stale/tampered/malformed callback_data — caller decides how to handle
            return null;
        }
    }

    private static string FormatValue(object? value) => value switch
    {
        null => "",
        Guid g => g.ToString("N"), // 32 chars, no dashes
        Enum e => e.ToString(),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!
    };

    private static object? ParseValue(string raw, Type targetType)
    {
        // An absent value formats as empty, which is how a nullable comes back as null.
        if (Nullable.GetUnderlyingType(targetType) is { } underlying)
            return raw.Length == 0 ? null : ParseValue(raw, underlying);

        if (targetType.IsEnum) return Enum.Parse(targetType, raw);
        if (targetType == typeof(Guid)) return Guid.ParseExact(raw, "N");
        return Convert.ChangeType(raw, targetType, CultureInfo.InvariantCulture);
    }
}