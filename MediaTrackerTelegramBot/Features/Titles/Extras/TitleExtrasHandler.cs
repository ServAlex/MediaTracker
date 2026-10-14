using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Titles.Extras;

/// <summary>
/// Where a title came from — each source's post — a search per tag for what it is grouped with,
/// removing a tag, and finding a duplicate detection missed.
/// </summary>
public sealed class TitleExtrasHandler(ICoreApi api, ReplyMarkupFactory markup) : CallbackHandler<TitleExtrasData>
{
	protected override async Task HandleAsync(TitleExtrasData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var sources = await api.GetSourcesForTitle(data.Id);

		var sb = new StringBuilder($"<b>{Escape(title.DisplayName)}</b>\n");
		foreach (var source in sources.OrderByDescending(s => s.IsPrimary).ThenBy(s => s.RegisteredDate))
		{
			sb.Append($"\n{Escape(source.ReleaserName)}\n{Escape(source.Link)}\n");
		}

		// The buttons are bare tags, to leave them room; this line says what they do.
		if (title.Tags.Count > 0)
			sb.Append("\nSearch:");

		await context.Bot.SendMessage(
			context.ChatId,
			sb.ToString(),
			parseMode: ParseMode.Html,
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			replyMarkup: await markup.ExtrasMenuAsync(title, sources.Count, new DetailsOrigin(context.MessageId, data.In)),
			cancellationToken: ct);
	}
}
