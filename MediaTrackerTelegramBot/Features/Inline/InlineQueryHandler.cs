using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.InlineQueryResults;
using MediaTrackerTelegramBot.Features.Titles.Tags;
using MediaTrackerTelegramBot.Messaging;

namespace MediaTrackerTelegramBot.Features.Inline;

/// <summary>
/// "@bot text" suggests titles, then tags, containing the text; "@bot #text" suggests tags only,
/// for <see cref="Titles.Tags.AddTagReplyHandler"/>; "@bot %text" titles only, for <see cref="Duplicates.Absorb.AbsorbReplyHandler"/>. The query carries no chat or replied-to message, so a pick
/// only posts text: a tag, the text as typed, or a title's name — with its id after '%', see
/// <see cref="PickedTitle"/>. Unless it answers a prompt, <see cref="Titles.Lists.ViaBotSearchHandler"/> searches for it.
/// </summary>
public sealed class InlineQueryHandler(ICoreApi api)
{
	// Telegram shows at most 50
	private const int MaxResults = 50;

	public async Task HandleAsync(ITelegramBotClient bot, InlineQuery query, CancellationToken ct)
	{
		var text = query.Query.Trim();
		var results = text switch
		{
			['#', ..] => await TagsAsync(text),
			// '%', not '!': phone keyboards move a space from before '!' to after it, and
			// "@bot! text" is no longer an inline query at all.
			['%', .. var rest] => await PickableTitlesAsync(rest.Trim()),
			_ => await TitlesAndTagsAsync(text)
		};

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
		var tags = await api.GetTags(text);

		return
		[
			.. text.Length == 0 ? [] : new[] { AsTyped(text) },
			.. await TitlesAsync(text, t => new InputTextMessageContent(t.Name)),
			.. tags.Select((tag, i) => Article($"tag{i}", tag, tag, null))
		];
	}

	/// <summary>Posting the id as well, so the reply names exactly one title.</summary>
	private Task<List<InlineQueryResult>> PickableTitlesAsync(string text) =>
		TitlesAsync(text, t => new InputTextMessageContent(PickedTitle.Html(t)) { ParseMode = ParseMode.Html });

	private async Task<List<InlineQueryResult>> TitlesAsync(string text, Func<TitleDto, InputTextMessageContent> posted) =>
		text.Length == 0
			? []
			: [
				.. (await api.GetTitles(query: text))
					.OrderBy(t => t.DisplayName, Alphabetical.Comparer)
					.Select(t => new InlineQueryResultArticle(t.Id.ToString("N"), t.DisplayName, posted(t)) { Description = Description(t) })
			];

	// With inline mode on, clients send "@bot text" only as a picked result, so the text is one.
	// Not a reply, it is searched for; a reply to the add-tag prompt makes it a new tag.
	private static InlineQueryResultArticle AsTyped(string text) => Article("typed", $"“{text}”", text, "As typed");

	private static string Description(TitleDto title) =>
		title.Tags.Count == 0 ? $"{title.Status}" : $"{title.Status} · {string.Join(" ", title.Tags)}";

	private static InlineQueryResultArticle Article(string id, string shown, string posted, string? description) =>
		new(id, shown, new InputTextMessageContent(posted)) { Description = description };
}
