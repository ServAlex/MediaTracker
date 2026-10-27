using MediaTracker.Ai.ReleaseParsing;
using Microsoft.Extensions.Logging;

namespace MediaTracker.Ai.Eval;

/// <summary>A post and what parsing it should give.</summary>
public sealed record EvalCase(string Id, string Channel, string Text, Expected Expected, string? Note);

public sealed record Expected(IReadOnlyList<string> Names, int Season, int? Year, IReadOnlyList<string> Tags, int? Part);

public sealed record Miss(string Field, string Want, string Got);

/// <summary>One parse of one case.</summary>
public sealed record Run(EvalCase Case, int Round, TimeSpan Time, ParsedRelease? Parsed, string? Error, int Repairs)
{
	public static readonly string[] Fields = ["names", "season", "year", "tags", "part"];

	// An errored or empty parse misses every field, so a model failing hard cannot shrink its own denominator.
	public IReadOnlyList<Miss> Misses { get; } = Score(Case.Expected, Parsed, Error);

	/// <summary>The answer, to tell whether rounds of one case agreed.</summary>
	public string Answer => Error ?? (Parsed is null ? "nothing" : Show(Parsed));

	private static List<Miss> Score(Expected want, ParsedRelease? got, string? error)
	{
		if (got is null)
			return [.. Fields.Select(f => new Miss(f, "", error ?? "nothing parsed"))];

		List<Miss> misses = [];
		// As matching sees names: case and punctuation aside.
		if (!want.Names.Select(ParsedReleaseValidator.Normalize).SequenceEqual(got.Names.Select(ParsedReleaseValidator.Normalize)))
			misses.Add(new Miss("names", string.Join(" | ", want.Names), string.Join(" | ", got.Names)));
		if (want.Season != got.Season)
			misses.Add(new Miss("season", $"{want.Season}", $"{got.Season}"));
		if (want.Year != got.Year)
			misses.Add(new Miss("year", $"{want.Year}", $"{got.Year}"));
		if (!want.Tags.Order().SequenceEqual(got.Tags.Order()))
			misses.Add(new Miss("tags", string.Join(" ", want.Tags.Order()), string.Join(" ", got.Tags.Order())));
		if (want.Part != got.Part)
			misses.Add(new Miss("part", $"{want.Part}", $"{got.Part}"));
		return misses;
	}

	private static string Show(ParsedRelease p) =>
		$"{string.Join(" | ", p.Names)} s{p.Season} y{p.Year} p{p.Part} {string.Join(" ", p.Tags.Order())}";
}

public static class Report
{
	public static void Write(string model, int cases, int rounds, IReadOnlyList<Run> runs)
	{
		var times = runs.Where(r => r.Error is null).Select(r => r.Time.TotalSeconds).Order().ToList();
		string Seconds(double s) => $"{s:0.0}s";

		Console.WriteLine($"== {model} — {cases} cases × {rounds} round(s)");
		Console.WriteLine(
			$"all right {runs.Count(r => r.Misses.Count == 0)}/{runs.Count}   " +
			string.Join("  ", Run.Fields.Select(f => $"{f} {runs.Count(r => r.Misses.All(m => m.Field != f))}")) +
			$"   errors {runs.Count(r => r.Error is not null)}   repairs {runs.Sum(r => r.Repairs)}");
		if (times.Count > 0)
			Console.WriteLine(
				$"time: median {Seconds(times[times.Count / 2])}  p90 {Seconds(times[(int)(times.Count * 0.9)])}  max {Seconds(times[^1])}");

		var varied = runs.GroupBy(r => r.Case.Id).Where(g => g.Select(r => r.Answer).Distinct().Count() > 1).Select(g => g.Key).ToList();
		if (varied.Count > 0) Console.WriteLine($"varied between rounds: {string.Join(", ", varied)}");

		var misses = runs
			.SelectMany(r => r.Misses.Select(m => (r.Case, Miss: m)))
			.GroupBy(x => (x.Case.Id, x.Miss))
			.OrderBy(g => g.Key.Id)
			.ToList();
		if (misses.Count > 0) Console.WriteLine("misses:");
		foreach (var group in misses)
		{
			var (id, miss) = group.Key;
			var @case = group.First().Case;
			Console.WriteLine(
				$"  {id} {@case.Expected.Names.FirstOrDefault()} — {miss.Field}: want {miss.Want}, got {miss.Got}" +
				(rounds > 1 ? $" (×{group.Count()})" : "") +
				(@case.Note is { } note ? $"  [{note}]" : ""));
		}

		Console.WriteLine();
	}
}

/// <summary>Counts what the validator repaired: output quality overstates model quality by that much.</summary>
public sealed class RepairLog : ILoggerProvider
{
	private int _count;

	public int Count => Volatile.Read(ref _count);

	public void Clear() => Interlocked.Exchange(ref _count, 0);

	public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName.EndsWith(nameof(LlmReleaseParser)));

	public void Dispose()
	{
	}

	private sealed class Logger(RepairLog log, bool parser) : ILogger
	{
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => parser;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (parser && formatter(state, exception).StartsWith("Release parsing repaired output"))
				Interlocked.Increment(ref log._count);
		}
	}
}
