using System.Diagnostics;
using MediaTracker.Ai;
using MediaTracker.Ai.ModelStatus;
using MediaTracker.Ai.RequestQuota;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Commands;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.DevTools;

/// <summary>
/// Why forwards may not be parsing: whether OpenRouter answers, whether the providers behind each
/// model are up, and what is left of the limits. OpenRouter's status page has no API to ask.
/// </summary>
public sealed class AiStatusHandler(IRequestQuota quota, IModelStatus models, IOptions<AiModuleOptions> ai)
	: CommandHandler("/aiStatus", "Check whether OpenRouter and the models are up, and the limits")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var options = ai.Value;
		var checks = new[] { (Model: options.Model, Role: "main") }
			.Concat(options.FallbackModels.Select(m => (Model: m, Role: "fallback")))
			.Select(async m => $"<b>{Escape(m.Model)}</b> ({m.Role})\n{await DescribeAsync(m.Model, ct)}")
			.ToList();

		List<string> lines = ["<b>OpenRouter</b>", await OpenRouterAsync(ct), $"our rate limit: {options.RequestsPerMinute} a minute"];
		foreach (var check in checks)
			lines.AddRange(["", await check]);

		await context.Bot.SendMessage(context.ChatId, string.Join("\n", lines), parseMode: ParseMode.Html, cancellationToken: ct);
	}

	private async Task<string> OpenRouterAsync(CancellationToken ct)
	{
		var watch = Stopwatch.StartNew();
		try
		{
			var daily = await quota.GetAsync(ct);
			return $"up, answered in {watch.ElapsedMilliseconds} ms\n{Describe(daily)}";
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
			return $"<b>unreachable</b> after {watch.ElapsedMilliseconds} ms: {Escape(e.Message)}";
		}
	}

	private async Task<string> DescribeAsync(string model, CancellationToken ct)
	{
		try
		{
			return await models.GetAsync(model, ct) switch
			{
				null => "<b>not found</b> on OpenRouter",
				[] => "<b>down</b>: no provider serves it",
				var endpoints => string.Join("\n", endpoints.Select(Describe))
			};
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
			return $"could not check: {Escape(e.Message)}";
		}
	}

	private static string Describe(ModelEndpoint e)
	{
		var state = e.UptimeLast5Minutes is 0 ? "<b>down</b>" : e.Status == 0 ? "up" : $"<b>degraded</b> (status {e.Status})";
		var latency = e.MedianLatency is { } p50 ? $", median latency {p50.TotalSeconds:0.0} s" : "";

		return $"{Escape(e.Provider)}: {state}\n" +
			$"uptime {Percent(e.UptimeLast5Minutes)} 5 min, {Percent(e.UptimeLast30Minutes)} 30 min, {Percent(e.UptimeLastDay)} day{latency}";
	}

	private static string Describe(DailyRequests? daily) =>
		daily is null
			? "no daily free-request quota for this key"
			: $"free requests today: <b>{daily.Remaining}</b> of {daily.Limit} left, {daily.Used} used\n" +
			  $"resets at {daily.ResetsAt:HH:mm} UTC, in {Until(daily.ResetsAt - DateTimeOffset.UtcNow)}";

	private static string Until(TimeSpan left) =>
		left.TotalHours >= 1 ? $"{(int)left.TotalHours} h {left.Minutes} min" : $"{Math.Max(0, left.Minutes)} min";

	private static string Percent(double? uptime) => uptime is { } p ? $"{p:0.#} %" : "–";
}
