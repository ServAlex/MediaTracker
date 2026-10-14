using MediaTracker.Ai;
using MediaTrackerContracts;
using MediaTrackerContracts.Duplicates;
using Microsoft.Extensions.Options;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Features.Releases;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Commands;
using MediaTrackerTelegramBot.Features.Duplicates;
using MediaTrackerTelegramBot.Features.Titles.Lists;

namespace MediaTrackerTelegramBot.Features.Queue;

/// <summary>How far a batch of forwards has got: the bot's own queue, then what Core still has to do.</summary>
public sealed class QueueHandler(ICoreApi api, ForwardQueue forwards, IOptions<AiModuleOptions> ai, Keyboards keyboards)
	: CommandHandler("/queue", "Show forwards waiting and background work left")
{
	public override bool Suggested => true;

	// Measured 2026-10-13: 76 lookups in a row, 5.9 s each on average (median 4.5 s), down from 10 s
	// once Cyrillic names went unsearched. Core runs one job at a time, and AniList's rate limit
	// sets most of it.
	private static readonly TimeSpan PerLookup = TimeSpan.FromSeconds(6);

	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var core = await api.GetStatus();
		var ids = core.ExternalIds;
		var lookups = core.ExternalIdLookups;
		var duplicates = core.DuplicateDetection;
		var candidates = await api.GetDuplicates();

		// The AI rate limit is the floor; each parse also takes its own time.
		var running = forwards.Handling ? 1 : 0;
		var parses = TimeSpan.FromMinutes((double)(forwards.Waiting + running) / ai.Value.RequestsPerMinute);

		List<string> lines =
		[
			"<b>Telegram bot</b>",
			Line("forwards ingest", forwards.Waiting, running, forwards.Failed, parses),
			$"handled since start: {forwards.Handled}",
			"",
			"<b>Core background jobs</b>",
			Line("external id lookups", lookups.Queued, lookups.Running, lookups.Failed,
				(lookups.Queued + lookups.Running) * PerLookup),
			// Duplicate detection takes milliseconds a title, so it gets no estimate.
			Line("duplicate detection", duplicates.Queued, duplicates.Running, duplicates.Failed, null),
			"",
			$"<b>Titles total</b>: {core.Titles}",
			// Not looked up yet is the lookups queued above.
			$"external id: {ids.Provisional} provisional, {ids.Approved} approved, {ids.NoMatch} no match",
			$"duplicate candidates: {candidates.Count} total, " +
				string.Join(", ", new[] { MatchTier.Strong, MatchTier.Probable, MatchTier.Weak }
					.Select(tier => $"{candidates.Count(c => c.Tier == tier)} {tier.ToString().ToLowerInvariant()}"))
		];

		// Where the counts above are worked off.
		var buttons = await keyboards.KeyboardAsync(
		[
			[("Review Ext ids", new ExternalIdListData(ResolutionState.Provisional))],
			[("Fill Ext ids", new ExternalIdListData(ResolutionState.NoMatch))],
			[("Review duplicates", new DuplicateReviewStartData(ReviewScope.All))]
		]);

		await context.Bot.SendMessage(
			context.ChatId, string.Join("\n", lines), parseMode: ParseMode.Html, replyMarkup: buttons, cancellationToken: ct);
	}

	/// <param name="left">How long what is queued and running should take; left out when nothing is.</param>
	// Every line the same fields in the same order, so they roughly line up.
	private static string Line(string name, int queued, int running, int failed, TimeSpan? left) =>
		$"{name}: {queued} queued, {running} running, {failed} failed" +
		(left is { } time && time > TimeSpan.Zero ? $", ~{Math.Ceiling(time.TotalMinutes)}min" : "");
}
