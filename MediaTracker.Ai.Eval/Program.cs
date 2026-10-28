using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using MediaTracker.Ai;
using MediaTracker.Ai.Eval;
using MediaTracker.Ai.ReleaseParsing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// dotnet run --project MediaTracker.Ai.Eval -- [--rounds N] [--case ID] [--cases PATH] [model ...]
var rounds = 1;
string? only = null;
string? casesPath = null;
var models = new List<string>();
for (var i = 0; i < args.Length; i++)
{
	switch (args[i])
	{
		case "--rounds": rounds = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
		case "--case": only = args[++i]; break;
		case "--cases": casesPath = Path.GetFullPath(args[++i]); break;
		default: models.Add(args[i]); break;
	}
}

var root = RepoRoot();
// The bot's own settings, so the eval runs what the bot runs; the key from Development or Ai__ApiKey.
var configuration = new ConfigurationBuilder()
	.AddJsonFile(Path.Combine(root, "MediaTrackerTelegramBot", "appsettings.json"))
	.AddJsonFile(Path.Combine(root, "MediaTrackerTelegramBot", "appsettings.Development.json"), optional: true)
	.AddEnvironmentVariables()
	.Build();
var ai = configuration.GetSection(AiModuleOptions.SectionName);
if (models.Count == 0) models.Add(ai[nameof(AiModuleOptions.Model)]!);

var cases = JsonSerializer.Deserialize<List<EvalCase>>(
		File.ReadAllText(casesPath ?? Path.Combine(root, "MediaTracker.Ai.Eval", "Cases", "release-parsing.json")),
		JsonSerializerOptions.Web)!
	.Where(c => only is null || c.Id == only)
	.ToList();

// Paced here rather than by the module's throttle, so a call's time is the model's alone.
var pace = TimeSpan.FromMinutes(1) / Math.Max(1, ai.GetValue(nameof(AiModuleOptions.RequestsPerMinute), 20));

foreach (var model in models)
{
	var repairs = new RepairLog();
	var services = new ServiceCollection()
		.AddLogging(b => b.SetMinimumLevel(LogLevel.Debug).AddProvider(repairs))
		.AddAiModule(o =>
		{
			ai.Bind(o);
			o.Model = model;
			o.FallbackModels = [];
			o.RequestsPerMinute = 6000;
		});
	await using var provider = services.BuildServiceProvider();
	var parser = provider.GetRequiredService<IReleaseParser>();

	var runs = new List<Run>();
	var started = Stopwatch.StartNew();
	for (var round = 0; round < rounds; round++)
	{
		foreach (var @case in cases)
		{
			var wait = pace * runs.Count - started.Elapsed;
			if (wait > TimeSpan.Zero) await Task.Delay(wait);

			repairs.Clear();
			var timer = Stopwatch.StartNew();
			ParsedRelease? parsed = null;
			string? error = null;
			try
			{
				parsed = await parser.ParseAsync(@case.Channel, @case.Text);
			}
			catch (Exception e)
			{
				error = $"{e.GetType().Name}: {e.Message.Split('\n')[0]}";
			}

			var run = new Run(@case, round, timer.Elapsed, parsed, error, repairs.Count);
			runs.Add(run);
			Console.Error.Write(run.Misses.Count == 0 ? "." : "x");
		}
	}

	Console.Error.WriteLine();
	Report.Write(model, cases.Count, rounds, runs);
}

static string RepoRoot()
{
	var directory = new DirectoryInfo(AppContext.BaseDirectory);
	while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MediaTracker.slnx")))
		directory = directory.Parent;
	return directory?.FullName ?? throw new InvalidOperationException("run from inside the repository");
}
