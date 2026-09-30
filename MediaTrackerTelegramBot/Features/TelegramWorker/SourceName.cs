using MediaTrackerContracts.TitleSources;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public static class SourceName
{
	public static string Of(TitleSourceDto source) => source.ReleaserName ?? source.ChannelId ?? "unnamed";
}
