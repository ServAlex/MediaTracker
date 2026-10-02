using System.Globalization;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

/// <summary>
/// The order every displayed list of title names or tags follows: Ukrainian alphabetical, case
/// ignored, numbers by value. Cyrillic comes before Latin, and ґ, є, і, ї sit in their alphabet
/// places — ordinal order would put them after я, and the invariant culture misplaces ґ and ї.
/// Numbers by value so "2 сезон" comes before "10 сезон".
/// </summary>
public static class Alphabetical
{
	public static readonly StringComparer Comparer = StringComparer.Create(
		CultureInfo.GetCultureInfo("uk-UA"),
		CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);

	public static IEnumerable<string> Sorted(this IEnumerable<string> values) => values.Order(Comparer);
}
