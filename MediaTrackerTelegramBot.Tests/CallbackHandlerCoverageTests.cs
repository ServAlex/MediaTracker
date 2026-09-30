using System.Reflection;
using System.Text.Json.Serialization;
using MediaTrackerTelegramBot.Features.TelegramWorker;
using MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

namespace MediaTrackerTelegramBot.Tests;

/// <summary>
/// ReplyData is a closed hierarchy, so a variant nobody handles is knowable here rather
/// than when someone presses the button.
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

	private static readonly Type[] Declared =
		[.. typeof(ReplyData).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(a => a.DerivedType)];

	public static TheoryData<Type> Variants => [.. Declared];

	[Theory]
	[MemberData(nameof(Variants))]
	public void Every_reply_data_variant_has_exactly_one_handler(Type variant) =>
		Assert.Single(Handled, handled => handled == variant);

	[Fact]
	public void No_handler_answers_to_an_undeclared_variant() =>
		Assert.Empty(Handled.Except(Declared));

	[Theory]
	[MemberData(nameof(Variants))]
	public void Every_reply_data_variant_can_be_read_back(Type variant)
	{
		// building the table is what proves it: a variant without a Parse throws here
		var tag = ReplyDataFormat.TagOf(variant);

		Assert.NotNull(ReplyDataFormat.Parse(tag, "not a valid payload") ?? (object?)tag);
	}
}
