using MediaTracker.Ai.ReleaseParsing;
using MediaTrackerContracts;
using MediaTrackerContracts.TitleSources;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Sources;

/// <summary>
/// Parses a source's kept post again and stores what it gives, for a parse that dropped a name.
/// The model is not deterministic, so the result may differ from the first parse in other ways too.
/// </summary>
public sealed class ReparseSourceHandler(ICoreApi api, IReleaseParser parser, Keyboards keyboards, TitleDetailsInList details)
	: CallbackHandler<ReparseSourceData>
{
	protected override async Task HandleAsync(ReparseSourceData data, CallbackContext context, CancellationToken ct)
	{
		var source = await api.GetSource(data.SourceId);
		var title = await api.GetTitle(source.TitleId);
		var name = $"<b>{Unlinked(source.ReleaserName)}</b>";

		string outcome;
		var changed = false;
		if (string.IsNullOrWhiteSpace(source.PostText))
		{
			outcome = $"{name} kept no post to parse";
		}
		else if (await parser.ParseAsync(source.ReleaserName ?? "", source.PostText, ct) is not { Names.Count: > 0 } parsed)
		{
			outcome = $"the parser found no names in {name}'s post; the source is left as it was";
		}
		else
		{
			await api.SetSourceParsed(source.Id, new ParsedSourceDto([.. parsed.Names], parsed.Season, parsed.Year, [.. parsed.Tags]));
			var changes = Changes(source, parsed);
			changed = changes.Count > 0;
			outcome = changed
				? $"reparsed {name}:\n{string.Join("\n", changes)}"
				: $"reparsed {name}: nothing changed";
		}

		var record = $"<b>{Escape(title.DisplayName)}</b>\n{outcome}";
		var redrawn = changed && data.Origin is { } origin
			&& await details.TryRedrawAsync(
				context.Bot, context.ChatId, origin, title.Id, new ChangeNote($"<i>{Escape(title.DisplayName)}\n{outcome}</i>", $"<i>{outcome}</i>"), ct);

		// The record of what the press did, like the primary source menu: no source buttons left to press.
		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			record,
			parseMode: ParseMode.Html,
			replyMarkup: redrawn ? null : await keyboards.RowAsync(TitleDetailsButtons.Row(title.Id)),
			cancellationToken: ct);
	}

	/// <summary>A line per field the parse changed, in HTML.</summary>
	private static List<string> Changes(TitleSourceDto before, ParsedRelease after)
	{
		List<string> lines = [];
		Compare("names", before.Names, after.Names);
		Compare("season", [before.ParsedSeason.ToString()], [after.Season.ToString()]);
		Compare("year", [.. Optional(before.Year)], [.. Optional(after.Year)]);
		Compare("tags", before.Tags, after.Tags);
		return lines;

		void Compare(string field, IReadOnlyList<string> was, IReadOnlyList<string> now)
		{
			if (!was.SequenceEqual(now, StringComparer.Ordinal))
				lines.Add($"{field}: {Escape(Join(now))} (was {Escape(Join(was))})");
		}

		static string Join(IReadOnlyList<string> values) => values.Count == 0 ? "none" : string.Join(", ", values);

		static IEnumerable<string> Optional(int? value) => value is { } v ? [v.ToString()] : [];
	}
}
