using MediaTrackerTelegramBot.DB.Enums;
using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.ChatRoles;

[ButtonTag("setRole")]
public record SetRoleData(ChatRole Role) : ReplyData
{
	public override string[] Values => [Role.ToString()];

	public static ReplyData? Parse(string rest) =>
		Value.Enum<ChatRole>(rest) is { } role ? new SetRoleData(role) : null;
}
