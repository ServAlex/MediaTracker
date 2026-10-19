using FastEndpoints;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.NotificationFeature;

public sealed record DismissNotificationRequest
{
	public Guid Id { get; init; }
}

// Dismissing twice is the same as dismissing once.
public sealed class DismissNotificationEndpoint(CoreContext db) : Endpoint<DismissNotificationRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Post("{id:guid}/dismiss");
		Group<NotificationsGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(DismissNotificationRequest req, CancellationToken ct)
	{
		var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == req.Id, ct);
		if (notification is null) return TypedResults.NotFound();

		notification.DismissedAt ??= DateTime.UtcNow;
		await db.SaveChangesAsync(ct);

		return TypedResults.NoContent();
	}
}
