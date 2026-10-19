using FastEndpoints;
using MediaTrackerContracts.Notifications;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.NotificationFeature;

public sealed class CountNotificationsEndpoint(CoreContext db) : EndpointWithoutRequest<Ok<NotificationCountDto>>
{
	public override void Configure()
	{
		Get("count");
		Group<NotificationsGroup>();
	}

	public override async Task<Ok<NotificationCountDto>> ExecuteAsync(CancellationToken ct) =>
		TypedResults.Ok(new NotificationCountDto(await db.Notifications.CountAsync(n => n.DismissedAt == null, ct)));
}
