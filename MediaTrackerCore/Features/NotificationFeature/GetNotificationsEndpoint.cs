using System.Text.Json;
using FastEndpoints;
using MediaTrackerContracts.Notifications;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.NotificationFeature;

public sealed class GetNotificationsEndpoint(CoreContext db) : EndpointWithoutRequest<Ok<List<NotificationDto>>>
{
	public override void Configure()
	{
		Get("/");
		Group<NotificationsGroup>();
	}

	public override async Task<Ok<List<NotificationDto>>> ExecuteAsync(CancellationToken ct)
	{
		var notifications = await db.Notifications
			.AsNoTracking()
			.Where(n => n.DismissedAt == null)
			.OrderByDescending(n => n.CreatedAt)
			.ToListAsync(ct);

		return TypedResults.Ok(notifications
			.Select(n => new NotificationDto(
				n.Id,
				n.Kind,
				n.Summary,
				n.Payload is null ? null : JsonDocument.Parse(n.Payload).RootElement.Clone(),
				n.CreatedAt))
			.ToList());
	}
}
