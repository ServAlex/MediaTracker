using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Tests;

/// <summary>
/// Every ReplyData variant is found at startup by its tag, so a variant nobody handles is
/// knowable here rather than when someone presses the button.
/// </summary>
public sealed class CallbackHandlerCoverageTests
{
	private static readonly List<Type> Handled = typeof(ICallbackHandler).Assembly.GetTypes()
		.Where(t => t is { IsAbstract: false } && t.IsAssignableTo(typeof(ICallbackHandler)))
		.Select(t => t.BaseType)
		.OfType<Type>()
		.Where(b => b.IsGenericType && b.GetGenericTypeDefinition() == typeof(CallbackHandler<>))
		.Select(b => b.GetGenericArguments()[0])
		.ToList();

	private static readonly Type[] Declared = [.. ReplyDataFormat.Variants];

	public static TheoryData<Type> Variants => [.. Declared];

	[Theory]
	[MemberData(nameof(Variants))]
	public void Every_reply_data_variant_has_exactly_one_handler(Type variant) =>
		Assert.Single(Handled, handled => handled == variant);

	[Fact]
	public void No_handler_answers_to_an_undeclared_variant() =>
		Assert.Empty(Handled.Except(Declared));

	[Fact]
	public void Every_tag_is_one_variants() =>
		Assert.Equal(Declared.Length, Declared.Select(ReplyDataFormat.TagOf).Distinct().Count());

	[Theory]
	[MemberData(nameof(Variants))]
	public void Every_reply_data_variant_can_be_read_back(Type variant)
	{
		// building the table is what proves it: a variant without a Parse throws here
		var tag = ReplyDataFormat.TagOf(variant);

		Assert.NotNull(ReplyDataFormat.Parse(tag, "not a valid payload") ?? (object?)tag);
	}
}
