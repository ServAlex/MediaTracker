using System.ComponentModel.DataAnnotations;
using MediaTrackerContracts.Notifications;

namespace MediaTrackerCore.DB.Entities;

/// <summary>
/// A user-facing notification, listed until someone dismisses it. Meant for the web UI; the bot
/// may later poll for undelivered rows and stamp <see cref="DeliveredToTelegramAt"/>.
/// </summary>
public class Notification
{
    public Guid Id { get; set; }

    public NotificationKind Kind { get; set; }

    [Required]
    [StringLength(500)]
    public required string Summary { get; set; }

    /// <summary>Kind-specific JSON payload — candidate ids, counts, title ids.</summary>
    public string? Payload { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Set when dismissed; a dismissed notification is no longer listed or counted.</summary>
    public DateTime? DismissedAt { get; set; }

    public DateTime? DeliveredToTelegramAt { get; set; }
}
