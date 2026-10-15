using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Features.Titles.Tags;
using MediaTrackerTelegramBot.Messaging;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;
using MediaTrackerTelegramBot.Features.Duplicates.Absorb;
using MediaTrackerTelegramBot.Features.Sources;
using MediaTrackerTelegramBot.Features.Titles.Lists;

namespace MediaTrackerTelegramBot.Features.Titles.Extras;

/// <summary>
/// Where a title came from — each source's post — a search per tag for what it is grouped with,
/// removing a tag, and finding a duplicate detection missed.
/// </summary>
public sealed class TitleExtrasHandler(ICoreApi api, Keyboards keyboards) : CallbackHandler<TitleExtrasData>
{
	protected override async Task HandleAsync(TitleExtrasData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var sources = await api.GetSourcesForTitle(data.Id);

		var sb = new StringBuilder($"<b>{Escape(title.DisplayName)}</b>\n");
		foreach (var source in sources.OrderByDescending(s => s.IsPrimary).ThenBy(s => s.RegisteredDate))
		{
			sb.Append($"\n{Unlinked(source.ReleaserName)}\n{Escape(source.Link)}\n");
		}

		// The buttons are bare tags, to leave them room; this line says what they do.
		if (title.Tags.Count > 0)
			sb.Append("\nSearch:");

		await context.Bot.SendMessage(
			context.ChatId,
			sb.ToString(),
			parseMode: ParseMode.Html,
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			replyMarkup: await keyboards.ColumnAsync(Menu(title, sources.Count, new DetailsOrigin(context.MessageId, data.In))),
			cancellationToken: ct);
	}

	/// <summary>A search per tag, removing one, reparsing a source, then finding a duplicate by hand.</summary>
	/// <param name="origin">The details the menu was opened from, which a tag removed or a source reparsed redraws.</param>
	private static List<(string Text, ReplyData Data)> Menu(TitleDto title, int sources, DetailsOrigin origin)
	{
		List<(string Text, ReplyData Data)> buttons =
			[.. title.Tags.Sorted().Select(tag => (TagLabel.Shorten(tag), (ReplyData)new TagSearchData(tag)))];
		if (buttons.Count > 0)
			buttons.Add(("Remove tag ...", new RemoveTagMenuData(title.Id, origin)));
		if (sources > 0)
			buttons.Add(("Reparse source ...", new ReparseMenuData(title.Id, origin)));
		buttons.Add(("Find duplicate to absorb", new AbsorbPromptData(title.Id)));
		return buttons;
	}
}
