using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Sources;

public sealed class ReparseMenuHandler(ICoreApi api, Keyboards keyboards) : CallbackHandler<ReparseMenuData>
{
	protected override async Task HandleAsync(ReparseMenuData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		// Core returns them unordered; the list and the buttons must number them alike.
		var sources = (await api.GetSourcesForTitle(data.Id))
			.OrderBy(s => s.RegisteredDate)
			.ToList();

		var text = new StringBuilder();
		text.AppendLine("Parse a source's post again, for");
		text.AppendLine($"<b>{Escape(title.DisplayName)}</b>");
		text.AppendLine();
		foreach (var (source, i) in sources.Select((s, i) => (s, i)))
		{
			var group = $"<a href=\"{Escape(source.Link)}\">{Escape(source.ReleaserName)}</a>";
			text.AppendLine($"{i + 1}. {group}: {Escape(string.Join(", ", source.Names))}");
		}

		await context.Bot.SendMessage(
			context.ChatId,
			text.ToString(),
			parseMode: ParseMode.Html,
			replyMarkup: await keyboards.ColumnAsync(
				// numbered as the message lists them
				sources.Select((source, i) => ($"{i + 1}. {source.ReleaserName}", (ReplyData)new ReparseSourceData(source.Id, data.Origin)))),
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			cancellationToken: ct);
	}
}
