using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class TitleDetailsHandler(ICoreApi api, ReplyMarkupFactory markup) : CallbackHandler<TitleDetailsData>
{
	protected override async Task HandleAsync(TitleDetailsData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var sources = await api.GetSourcesForTitle(data.Id);
		var primarySource = sources.FirstOrDefault(s => s.IsPrimary);

		var sb = new StringBuilder();
		sb.AppendLine($"{title.Name}");
		sb.AppendLine($"status: {title.Status}");
		sb.AppendLine();
		sb.AppendLine("tags:");
		sb.AppendLine($"{string.Join(", ", title.Tags)}");
		if (title.ExternalLinks.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("external links:");
			sb.AppendLine(string.Join("\n", title.ExternalLinks));
		}

		var externalIdLinks = ExternalIdLinks.For(title.ExternalIds);
		if (externalIdLinks.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine($"external databases ({title.ExternalIds!.State}):");
			sb.AppendLine(string.Join("\n", externalIdLinks));
		}

		if (primarySource is not null)
		{
			sb.AppendLine();
			sb.AppendLine($"main source: {primarySource.ReleaserName}");
			sb.AppendLine($"{primarySource.Link}");
			sb.AppendLine();
			sb.AppendLine($"{string.Join(", ", primarySource.Tags)}");
		}

		if (sources.Any(s => !s.IsPrimary))
		{
			sb.AppendLine();
			sb.AppendLine($"other sources: {string.Join(", ", sources
				.Where(s => !s.IsPrimary)
				.Select(s => s.ReleaserName))}");
		}

		await context.Bot.SendMessage(
			context.ChatId,
			sb.ToString(),
			replyMarkup: await markup.TitleDetailsMenuAsync(title),
			cancellationToken: ct);
	}
}
