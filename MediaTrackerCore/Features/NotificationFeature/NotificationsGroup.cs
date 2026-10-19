using FastEndpoints;

namespace MediaTrackerCore.Features.NotificationFeature;

/// <summary>Notifications nobody has dismissed yet. Dismissing is the only state they have.</summary>
public sealed class NotificationsGroup : Group
{
	public NotificationsGroup() => Configure("notifications", ep => ep.Description(d => d.WithTags("Notifications")));
}
