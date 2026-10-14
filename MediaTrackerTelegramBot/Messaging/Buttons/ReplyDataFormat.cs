using System.Reflection;
using System.Text.Json.Serialization.Metadata;

namespace MediaTrackerTelegramBot.Messaging.Buttons;

/// <summary>
/// Maps each <see cref="ReplyData"/> variant to its tag and its reader. Built once from the
/// variants themselves, each named by its <see cref="ButtonTagAttribute"/>, so adding one is
/// adding a record beside its handler. Reflection runs here and nowhere else; a variant missing its
/// tag or its <c>Parse</c>, or two sharing a tag, fail at startup rather than when someone presses the button.
/// </summary>
public static class ReplyDataFormat
{
	private static readonly Dictionary<Type, string> TagByType;
	private static readonly Dictionary<string, Func<string, ReplyData?>> ReaderByTag;

	static ReplyDataFormat()
	{
		TagByType = typeof(ReplyData).Assembly.GetTypes()
			.Where(t => t is { IsAbstract: false } && t.IsSubclassOf(typeof(ReplyData)))
			.ToDictionary(t => t, t => t.GetCustomAttribute<ButtonTagAttribute>()?.Tag
				?? throw new InvalidOperationException($"{t.Name} has no [ButtonTag]"));

		ReaderByTag = TagByType.ToDictionary(entry => entry.Value, entry => Reader(entry.Key));
	}

	public static IEnumerable<Type> Variants => TagByType.Keys;

	public static string TagOf(Type variant) => TagByType[variant];

	public static ReplyData? Parse(string tag, string rest) =>
		ReaderByTag.TryGetValue(tag, out var read) ? read(rest) : null;

	/// <summary>Writes and reads a variant as JSON under its tag, for the cache.</summary>
	public static void Polymorphism(JsonTypeInfo info)
	{
		if (info.Type != typeof(ReplyData)) return;

		info.PolymorphismOptions = new JsonPolymorphismOptions { TypeDiscriminatorPropertyName = "t" };
		foreach (var (type, tag) in TagByType)
			info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(type, tag));
	}

	private static Func<string, ReplyData?> Reader(Type variant)
	{
		// FlattenHierarchy: the id-only variants inherit Parse from their generic base.
		var parse = variant.GetMethod(
			"Parse",
			BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
			[typeof(string)]);

		return parse?.CreateDelegate<Func<string, ReplyData?>>()
			?? throw new InvalidOperationException($"{variant.Name} has no static Parse(string)");
	}
}
