using System.Text.Json;

namespace MediaTrackerContracts.Notifications;

/// <param name="Payload">Kind-specific; see <see cref="NotificationKind"/>.</param>
public record NotificationDto(Guid Id, NotificationKind Kind, string Summary, JsonElement? Payload, DateTime CreatedAt);

public record NotificationCountDto(int Count);
