using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Features.TelegramWorker.Messages;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.InlineQueryResults;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Inline;

/// <summary>
/// "@bot text" suggests titles, then tags, containing the text; "@bot #text" suggests tags only,
/// for <see cref="AddTagReplyHandler"/>. The query carries no chat or replied-to message, so a pick
/// only posts text: a tag, a title's name or the text as typed, which <see cref="ViaBotSearchHandler"/>
/// searches for unless it answers a prompt.
/// </summary>
public sealed class InlineQueryHandler(ICoreApi api)
{
	// Telegram shows at most 50
	private const int MaxResults = 50;

	public async Task HandleAsync(ITelegramBotClient bot, InlineQuery query, CancellationToken ct)
	{
		var text = query.Query.Trim();
		var results = text.StartsWith('#') ? await TagsAsync(text) : await TitlesAndTagsAsync(text);

		await bot.AnswerInlineQuery(query.Id, results.Take(MaxResults), cacheTime: 0, isPersonal: true, cancellationToken: ct);
	}

	private async Task<List<InlineQueryResult>> TagsAsync(string text)
	{
		var typed = AddTagReplyHandler.Normalize(text);
		var tags = await api.GetTags(typed?.TrimStart('#'));

		List<InlineQueryResult> results = [];
		if (typed is not null && !tags.Contains(typed, StringComparer.OrdinalIgnoreCase))
			results.Add(AsTyped(typed));

		results.AddRange(tags.Select((tag, i) => Article($"tag{i}", tag, tag, null)));
		return results;
	}

	private async Task<List<InlineQueryResult>> TitlesAndTagsAsync(string text)
	{
		var titles = text.Length == 0 ? [] : await api.GetTitles(query: text);
		var tags = await api.GetTags(text);

		return
		[
			.. text.Length == 0 ? [] : new[] { AsTyped(text) },
			.. titles
				.OrderBy(t => t.Shown(), Alphabetical.Comparer)
				.Select(t => Article(t.Id.ToString("N"), t.Shown(), t.Name, Description(t))),
			.. tags.Select((tag, i) => Article($"tag{i}", tag, tag, null))
		];
	}

	// With inline mode on, clients send "@bot text" only as a picked result, so the text is one.
	// Not a reply, it is searched for; a reply to the add-tag prompt makes it a new tag.
	private static InlineQueryResultArticle AsTyped(string text) => Article("typed", $"“{text}”", text, "As typed");

	private static string Description(TitleDto title) =>
		title.Tags.Count == 0 ? $"{title.Status}" : $"{title.Status} · {string.Join(" ", title.Tags)}";

	private static InlineQueryResultArticle Article(string id, string shown, string posted, string? description) =>
		new(id, shown, new InputTextMessageContent(posted)) { Description = description };
}
