using System.Text.Json;
using MediaTrackerContracts.Notifications;
using MediaTrackerCore.DB;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.NotificationFeature;

/// <summary>Notifications nobody has dismissed yet. Dismissing is the only state they have.</summary>
public static class NotificationEndpoints
{
    public static RouteGroupBuilder MapNotificationEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetAll);
        group.MapGet("/count", Count);
        group.MapPost("/{id:guid}/dismiss", Dismiss);
        return group;
    }

    private static async Task<Ok<List<NotificationDto>>> GetAll(CoreContext db, CancellationToken ct)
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

    private static async Task<Ok<NotificationCountDto>> Count(CoreContext db, CancellationToken ct) =>
        TypedResults.Ok(new NotificationCountDto(await db.Notifications.CountAsync(n => n.DismissedAt == null, ct)));

    // Dismissing twice is the same as dismissing once.
    private static async Task<Results<NoContent, NotFound>> Dismiss(Guid id, CoreContext db, CancellationToken ct)
    {
        var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct);
        if (notification is null) return TypedResults.NotFound();

        notification.DismissedAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return TypedResults.NoContent();
    }
}
