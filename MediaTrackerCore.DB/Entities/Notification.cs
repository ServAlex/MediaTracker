using System.ComponentModel.DataAnnotations;

namespace MediaTrackerCore.DB.Entities;

/// <summary>
/// A user-facing notification. Listed in the web UI and delivered to Telegram by the bot, which
/// polls for undelivered rows and stamps <see cref="DeliveredToTelegramAt"/>.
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

    public DateTime? ReadAt { get; set; }

    public DateTime? DeliveredToTelegramAt { get; set; }
}
