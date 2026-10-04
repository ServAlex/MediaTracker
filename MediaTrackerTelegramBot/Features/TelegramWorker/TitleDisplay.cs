using MediaTrackerContracts.Titles;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

public static class TitleDisplay
{
	/// <summary>The bare name when Core sent no display name, as one that predates it does.</summary>
	public static string Shown(this TitleDto title) => title.DisplayName ?? title.Name;
}
