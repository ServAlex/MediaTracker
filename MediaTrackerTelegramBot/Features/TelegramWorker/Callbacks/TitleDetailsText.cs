using System.Text;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using Telegram.Bot.Types;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

/// <summary>
/// The details message body. Shared, because approving ids rewrites the same message the
/// details view sent.
/// </summary>
public static class TitleDetailsText
{
	public static string Render(TitleDto title, List<TitleSourceDto> sources)
	{
		var primarySource = sources.FirstOrDefault(s => s.IsPrimary);

		var sb = new StringBuilder();
		sb.AppendLine($"<b>{Escape(title.Shown())}</b>");
		sb.AppendLine($"status: <b>{title.Status}</b>");
		if (title.AiringYear is { } year)
			sb.AppendLine($"airing season: <b>{(title.AiringSeason is { } season ? $"{season.ToString().ToLowerInvariant()} " : "")}{year}</b>");
		if (title.AiringStartDate is { } start)
			sb.AppendLine($"airing start: <b>{start:yyyy-MM-dd}</b>");
		if (title.Tags.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("tags:");
			sb.AppendLine(Escape(string.Join(", ", title.Tags.Sorted())));
		}

		if (title.AggregatedNames.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("alternative names:");
			sb.AppendLine(Escape(string.Join("\n", title.AggregatedNames.Sorted())));
		}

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
			sb.AppendLine(Escape(string.Join(", ", primarySource.Tags.Sorted())));
		}

		if (sources.Any(s => !s.IsPrimary))
		{
			sb.AppendLine();
			sb.AppendLine($"other sources: {Escape(string.Join(", ", sources
				.Where(s => !s.IsPrimary)
				.Select(s => s.ReleaserName)))}");
		}

		return sb.ToString();
	}

	/// <summary>
	/// The first link <see cref="Render"/> writes. Named rather than left to Telegram, which
	/// does not always preview one.
	/// </summary>
	public static LinkPreviewOptions Preview(TitleDto title, List<TitleSourceDto> sources) =>
		(title.ExternalLinks.FirstOrDefault()
			?? ExternalIdLinks.For(title.ExternalIds).FirstOrDefault()
			?? sources.FirstOrDefault(s => s.IsPrimary)?.Link) is { } url
			? new LinkPreviewOptions { Url = url }
			: new LinkPreviewOptions { IsDisabled = true };
}
