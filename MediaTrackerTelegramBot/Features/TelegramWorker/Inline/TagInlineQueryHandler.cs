using MediaTrackerContracts;
using MediaTrackerTelegramBot.Features.TelegramWorker.Messages;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.InlineQueryResults;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Inline;

/// <summary>
/// "@bot text" suggests tags containing the text. The query carries no chat or replied-to message,
/// so the pick only posts the tag; <see cref="AddTagReplyHandler"/> learns the title from the reply.
/// </summary>
public sealed class TagInlineQueryHandler(ICoreApi api)
{
	// Telegram shows at most 50
	private const int MaxResults = 50;

	public async Task HandleAsync(ITelegramBotClient bot, InlineQuery query, CancellationToken ct)
	{
		var typed = AddTagReplyHandler.Normalize(query.Query);
		var tags = await api.GetTags(typed?.TrimStart('#'));

		List<InlineQueryResult> results = [];
		if (typed is not null && !tags.Contains(typed, StringComparer.OrdinalIgnoreCase))
			results.Add(Article("new", typed, "New tag"));

		results.AddRange(tags.Take(MaxResults - results.Count).Select((tag, i) => Article(i.ToString(), tag, null)));

		await bot.AnswerInlineQuery(query.Id, results, cacheTime: 0, isPersonal: true, cancellationToken: ct);
	}

	private static InlineQueryResultArticle Article(string id, string tag, string? description) =>
		new(id, tag, new InputTextMessageContent(tag)) { Description = description };
}
