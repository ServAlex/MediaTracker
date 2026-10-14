using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Sources;

public sealed class PrimarySourceMenuHandler(ICoreApi api, Keyboards keyboards)
	: CallbackHandler<PrimarySourceMenuData>
{
	protected override async Task HandleAsync(PrimarySourceMenuData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		// Core returns them unordered; the list and the buttons must number them alike.
		var sources = (await api.GetSourcesForTitle(data.Id))
			.OrderBy(s => s.RegisteredDate)
			.ToList();

		var text = new StringBuilder();
		text.AppendLine("Select primary source for");
		text.AppendLine($"<b>{Escape(title.DisplayName)}</b>");
		text.AppendLine();
		foreach (var (source, i) in sources.Select((s, i) => (s, i)))
		{
			var group = $"<a href=\"{Escape(source.Link)}\">{Escape(source.ReleaserName)}</a>";
			text.AppendLine($"{i + 1}. {group}{(source.IsPrimary ? " ★" : "")}");
		}

		await context.Bot.SendMessage(
			context.ChatId,
			text.ToString(),
			parseMode: ParseMode.Html,
			replyMarkup: await keyboards.ColumnAsync(
				// numbered to match the message's list, since groups can repeat
				sources.Select((source, i) => (
					$"{i + 1}. {source.ReleaserName}{(source.IsPrimary ? " ★" : "")}",
					(ReplyData)new SetPrimarySourceData(source.Id, new DetailsOrigin(context.MessageId, data.In))))),
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			cancellationToken: ct);
	}
}
