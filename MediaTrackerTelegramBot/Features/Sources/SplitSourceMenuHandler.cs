using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Sources;

/// <summary>The sources a wrong join or merge may have brought: every one but the main source.</summary>
public sealed class SplitSourceMenuHandler(ICoreApi api, Keyboards keyboards)
	: CallbackHandler<SplitSourceMenuData>
{
	protected override async Task HandleAsync(SplitSourceMenuData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		// Core returns them unordered; the list and the buttons must number them alike.
		var sources = (await api.GetSourcesForTitle(data.Id))
			.Where(s => !s.IsPrimary)
			.OrderBy(s => s.RegisteredDate)
			.ToList();

		var text = new StringBuilder();
		text.AppendLine("Split a source off");
		text.AppendLine($"<b>{Escape(title.DisplayName)}</b>");
		text.AppendLine("into a title of its own:");
		text.AppendLine();
		foreach (var (source, i) in sources.Select((s, i) => (s, i)))
			text.AppendLine($"{i + 1}. <a href=\"{Escape(source.Link)}\">{Escape(source.ReleaserName)}</a>");

		await context.Bot.SendMessage(
			context.ChatId,
			text.ToString(),
			parseMode: ParseMode.Html,
			replyMarkup: await keyboards.ColumnAsync(
				// numbered to match the message's list, since groups can repeat
				sources.Select((source, i) => (
					$"{i + 1}. {source.ReleaserName}",
					(ReplyData)new SplitSourceData(source.Id, new DetailsOrigin(context.MessageId, data.In))))),
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			cancellationToken: ct);
	}
}
