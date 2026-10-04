using MediaTracker.Ai;
using MediaTrackerContracts;
using MediaTrackerContracts.Status;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>How far a batch of forwards has got: the bot's own queue, then what Core still has to do.</summary>
public sealed class QueueHandler(ICoreApi api, ForwardQueue forwards, IOptions<AiModuleOptions> ai)
	: CommandHandler("/queue", "Show forwards waiting and background work left")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var core = await api.GetStatus();
		var ids = core.ExternalIds;
		var lookups = core.ExternalIdLookups;
		var duplicates = core.DuplicateDetection;

		List<string> lines =
		[
			"Forwards",
			$"waiting: {forwards.Waiting}, being handled: {(forwards.Handling ? 1 : 0)}",
			$"handled since start: {forwards.Handled} ({forwards.Failed} failed)"
		];

		// The AI rate limit is the floor; each parse also takes its own time.
		if (forwards.Waiting > 0)
		{
			var minutes = Math.Ceiling((double)forwards.Waiting / ai.Value.RequestsPerMinute);
			lines.Add($"at least {minutes} min to go at {ai.Value.RequestsPerMinute} a minute");
		}

		lines.AddRange(
		[
			"",
			$"Titles: {core.Titles}",
			$"external id: {ids.Unresolved} not looked up yet, {ids.Provisional} provisional, {ids.Approved} approved, {ids.NoMatch} no match",
			"",
			"Core background jobs",
			$"external id lookups: {Jobs(lookups)}",
			$"duplicate detection: {Jobs(duplicates)}"
		]);

		await context.Bot.SendMessage(context.ChatId, string.Join("\n", lines), cancellationToken: ct);
	}

	private static string Jobs(JobCountsDto jobs) =>
		$"{jobs.Queued} queued{(jobs.Retrying > 0 ? $" ({jobs.Retrying} retrying)" : "")}, {jobs.Running} running, {jobs.Failed} failed";
}
