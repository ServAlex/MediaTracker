using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class PrimarySourceMenuHandler(ICoreApi api, ReplyMarkupFactory markup)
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
			var name = Escape(SourceName.Of(source));
			var group = source.Link is null ? name : $"<a href=\"{Escape(source.Link)}\">{name}</a>";
			text.AppendLine($"{i + 1}. {group}{(source.IsPrimary ? " ★" : "")}");
		}

		await context.Bot.SendMessage(
			context.ChatId,
			text.ToString(),
			parseMode: ParseMode.Html,
			replyMarkup: await markup.PrimarySourceMenuAsync(sources, new DetailsOrigin(context.MessageId, data.In)),
			linkPreviewOptions: new LinkPreviewOptions { IsDisabled = true },
			cancellationToken: ct);
	}
}
