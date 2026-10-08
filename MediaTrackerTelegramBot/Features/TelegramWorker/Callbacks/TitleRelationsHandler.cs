using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>
/// Where a title came from — each source's post — a search per tag for what it is grouped with,
/// and finding a duplicate detection missed.
/// </summary>
public sealed class TitleRelationsHandler(ICoreApi api, ReplyMarkupFactory markup) : CallbackHandler<TitleRelationsData>
{
	protected override async Task HandleAsync(TitleRelationsData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var sources = await api.GetSourcesForTitle(data.Id);

		var sb = new StringBuilder($"<b>{Escape(title.Shown())}</b>\n");
		foreach (var source in sources.OrderByDescending(s => s.IsPrimary).ThenBy(s => s.RegisteredDate))
		{
			sb.Append($"\n{Escape(SourceName.Of(source))}\n");
			if (source.Link is { } link)
				sb.Append($"{Escape(link)}\n");
		}

		// The buttons are bare tags, to leave them room; this line says what they do.
		if (title.Tags.Count > 0)
			sb.Append("\nSearch:");

		await context.Bot.SendMessage(
			context.ChatId,
			sb.ToString(),
			parseMode: ParseMode.Html,
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			replyMarkup: await markup.RelationsMenuAsync(title),
			cancellationToken: ct);
	}
}
