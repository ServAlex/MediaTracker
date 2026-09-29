using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MediaTrackerTelegramBot.Tests.Replay;

public static partial class Snapshot
{
	/// <summary>
	/// The handler's whole observable output: what it sent, what it asked of Core and the
	/// model, and what it left in the database.
	/// </summary>
	public static string Build(CapturedSession session, ReplayResult result)
	{
		var seeded = session.BotDbBefore.CallbackDataCache.Select(c => c.Id.ToString("N")).ToHashSet();

		var snapshot = new JsonObject
		{
			["outbound"] = new JsonArray([.. result.Outbound.Select(o => Scrub(o, seeded))]),
			["coreCalls"] = new JsonArray([.. result.CoreCalls.Select(c => Scrub(c, seeded))]),
			["parserCalls"] = new JsonArray([.. result.ParserCalls.Select(c => JsonValue.Create(c))]),
			["botDbAfter"] = new JsonObject
			{
				["chatConfigs"] = new JsonArray([.. result.BotDbAfter.ChatConfigs.Select(c => new JsonObject
				{
					["chatId"] = c.ChatId,
					["role"] = c.Role.ToString(),
					["chatName"] = c.ChatName
				})]),
				["callbackDataCache"] = new JsonArray([.. CacheRows(result, seeded)])
			},
			["exception"] = result.Exception
		};

		return snapshot.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
	}

	// A row the handler wrote gets a fresh Guid, which also decides where the query's
	// ORDER BY puts it — so rows are grouped and sorted by payload instead, and only rows
	// carried in from the capture keep their real id and expiry.
	private static IEnumerable<JsonObject> CacheRows(ReplayResult result, HashSet<string> seeded) =>
		result.BotDbAfter.CallbackDataCache
			.Select(row => (IsNew: !seeded.Contains(row.Id.ToString("N")), Row: row))
			.OrderBy(x => x.IsNew)
			.ThenBy(x => x.Row.Payload, StringComparer.Ordinal)
			.Select(x => new JsonObject
			{
				["id"] = x.IsNew ? "{new}" : x.Row.Id.ToString("N"),
				["payload"] = x.Row.Payload,
				["expiresAt"] = x.IsNew ? "{new}" : x.Row.ExpiresAt.ToString("O")
			});

	private static JsonNode? Scrub(JsonNode? node, HashSet<string> seeded) => node switch
	{
		JsonObject o => new JsonObject(o.Select(p => KeyValuePair.Create(p.Key, Scrub(p.Value, seeded)))),
		JsonArray a => new JsonArray([.. a.Select(v => Scrub(v, seeded))]),
		JsonValue v when v.TryGetValue<string>(out var s) => JsonValue.Create(ScrubRefs(s, seeded)),
		_ => node?.DeepClone()
	};

	private static string ScrubRefs(string value, HashSet<string> seeded) =>
		CacheRef().Replace(value, m => seeded.Contains(m.Groups[1].Value) ? m.Value : "r:{new}");

	// anchored: "tr:<guid>" ends in something that looks like a reference but is not one
	[GeneratedRegex("^r:([0-9a-f]{32})$")]
	private static partial Regex CacheRef();
}
