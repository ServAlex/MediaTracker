using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.ExternalIds.Add;

/// <summary>One of the entries a name searched on AniList found, picked to add a title for.</summary>
[ButtonTag("ape")]
public record PickEntryData(int AniListId) : ReplyData
{
	public override string[] Values => [AniListId.ToString()];

	public static ReplyData? Parse(string rest) =>
		int.TryParse(rest, out var id) && id > 0 ? new PickEntryData(id) : null;
}
