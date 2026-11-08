using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.DB.Enums;

namespace MediaTrackerTelegramBot.Features.Releases;

public static class ChatRoleStatus
{
	/// <summary>The status a forward into the chat sets; none for the default role, which only registers.</summary>
	public static TitleStatus? StatusToSet(this ChatRole role) => role switch
	{
		ChatRole.NotDecided => TitleStatus.NotDecided,
		ChatRole.ToWatch => TitleStatus.ToWatch,
		ChatRole.Watching => TitleStatus.Watching,
		ChatRole.CatchingUp => TitleStatus.CatchingUp,
		ChatRole.Completed => TitleStatus.Completed,
		ChatRole.Paused => TitleStatus.Paused,
		ChatRole.Dropped => TitleStatus.Dropped,
		ChatRole.Skip => TitleStatus.Skip,
		_ => null
	};
}
