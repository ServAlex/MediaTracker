using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleDetailsHandler(ICoreApi api, ReplyMarkupFactory markup) : CallbackHandler<TitleDetailsData>
{
	protected override async Task HandleAsync(TitleDetailsData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var sources = await api.GetSourcesForTitle(data.Id);
		var primarySource = sources.FirstOrDefault(s => s.IsPrimary);

		var sb = new StringBuilder();
		sb.AppendLine($"<b>{Escape(title.Name)}</b>");
		sb.AppendLine($"status: <b>{title.Status}</b>");
		sb.AppendLine();
		sb.AppendLine("tags:");
		sb.AppendLine(Escape(string.Join(", ", title.Tags)));
		if (title.ExternalLinks.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("external links:");
			sb.AppendLine(Escape(string.Join("\n", title.ExternalLinks)));
		}

		var externalIdLinks = ExternalIdLinks.For(title.ExternalIds);
		if (externalIdLinks.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine($"external databases ({title.ExternalIds!.State}):");
			sb.AppendLine(Escape(string.Join("\n", externalIdLinks)));
		}

		if (primarySource is not null)
		{
			sb.AppendLine();
			sb.AppendLine($"main source: {Escape(primarySource.ReleaserName)}");
			sb.AppendLine(Escape(primarySource.Link));
			sb.AppendLine();
			sb.AppendLine(Escape(string.Join(", ", primarySource.Tags)));
		}

		if (sources.Any(s => !s.IsPrimary))
		{
			sb.AppendLine();
			sb.AppendLine($"other sources: {Escape(string.Join(", ", sources
				.Where(s => !s.IsPrimary)
				.Select(s => s.ReleaserName)))}");
		}

		await context.Bot.SendMessage(
			context.ChatId,
			sb.ToString(),
			parseMode: ParseMode.Html,
			replyMarkup: await markup.TitleDetailsMenuAsync(title),
			cancellationToken: ct);
	}
}
