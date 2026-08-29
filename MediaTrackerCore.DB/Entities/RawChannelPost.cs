using System.ComponentModel.DataAnnotations;

namespace MediaTrackerCore.DB.Entities;

/// <summary>
/// The original Telegram post a <see cref="TitleSource"/> was created from, retained verbatim.
/// </summary>
/// <remarks>
/// <para>
/// Retention exists so a catastrophic merge is recoverable by reprocessing held data rather than
/// by re-forwarding messages by hand. <see cref="ChannelName"/> is an input to the parser, so it
/// must be stored or a reprocess would produce different results.
/// </para>
/// <para>
/// <b>Reprocessing does not reproduce the original parse.</b> The LLM is non-deterministic and the
/// model and prompt will have moved on. This supports human recovery and re-deriving something
/// reasonable; <see cref="TitleSource.Names"/> remains the record of what was actually decided.
/// </para>
/// <para>
/// Normal flow stores one post per source — a source is forwarded once to register a season, not
/// once per episode — but the relationship allows several.
/// </para>
/// </remarks>
public class RawChannelPost
{
    public Guid Id { get; set; }

    public Guid TitleSourceId { get; set; }
    public TitleSource? TitleSource { get; set; }

    /// <summary>Channel display name at the time of import. A parser input, not decoration.</summary>
    [Required]
    [StringLength(255)]
    public required string ChannelName { get; set; }

    /// <summary>Full post text, unmodified.</summary>
    [Required]
    public required string Text { get; set; }

    /// <summary>Permalink back to the post, where one could be derived.</summary>
    [StringLength(2048)]
    public string? Link { get; set; }

    public long? MessageId { get; set; }

    [StringLength(255)]
    public string? ChannelId { get; set; }

    public DateTime ReceivedAt { get; set; }
}
