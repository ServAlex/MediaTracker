using System.Reflection;
using System.Text.Json.Serialization;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// Maps each <see cref="ReplyData"/> variant to its tag and its reader. Built once from the
/// JsonDerivedType attributes, which already name every variant, so adding one is still just
/// adding a record. Reflection runs here and nowhere else; a variant missing its
/// <c>Parse</c> fails at startup rather than when someone presses the button.
/// </summary>
public static class ReplyDataFormat
{
	private static readonly Dictionary<Type, string> TagByType;
	private static readonly Dictionary<string, Func<string, ReplyData?>> ReaderByTag;

	static ReplyDataFormat()
	{
		TagByType = typeof(ReplyData).GetCustomAttributes<JsonDerivedTypeAttribute>()
			.ToDictionary(a => a.DerivedType, a => (string)a.TypeDiscriminator!);

		ReaderByTag = TagByType.ToDictionary(entry => entry.Value, entry => Reader(entry.Key));
	}

	public static string TagOf(Type variant) => TagByType[variant];

	public static ReplyData? Parse(string tag, string rest) =>
		ReaderByTag.TryGetValue(tag, out var read) ? read(rest) : null;

	private static Func<string, ReplyData?> Reader(Type variant)
	{
		// FlattenHierarchy: the id-only variants inherit Parse from their generic base.
		var parse = variant.GetMethod(
			nameof(NoopData.Parse),
			BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
			[typeof(string)]);

		return parse?.CreateDelegate<Func<string, ReplyData?>>()
			?? throw new InvalidOperationException($"{variant.Name} has no static Parse(string)");
	}
}
