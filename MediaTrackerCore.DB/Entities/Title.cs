using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using MediaTrackerContracts.Titles;

namespace MediaTrackerCore.DB.Entities;

public class Title
{
    public Guid Id { get; set; }

    /// <summary>
    /// The display name. Seeded at creation from the first source name, composed with the season
    /// suffix when <c>ParsedSeason &gt; 1</c> (<c>"Пихкиця, 2 сезон"</c>), and editable afterwards.
    /// </summary>
    /// <remarks>
    /// This is the <b>only</b> place a season marker is stored in text. Names used for matching
    /// never carry one. Awkward cases — <c>Attack on Titan Final Season Part 2</c>, whose sequel
    /// depth is 6 but which nobody calls "season 6" — are fixed by editing this field rather than
    /// by a rule.
    /// </remarks>
    [Required]
    [StringLength(500)]
    public required string Name { get; set; }

    /// <summary>
    /// Names stored on the title itself: those from the external source (AniList), plus any edited
    /// <see cref="Name"/> rescued from a title merged into this one.
    /// </summary>
    /// <remarks>
    /// <b>Append-only from machine writers.</b> External-ID resolution adds to this list and must
    /// never replace it, or a re-resolve would discard user-entered names and names rescued during
    /// a merge. The same applies to a full-object update from the API.
    /// <para>
    /// This is not the whole matching corpus — see <see cref="AggregatedNames"/>.
    /// </para>
    /// </remarks>
    public List<string> AlternativeNames { get; set; } = [];

    /// <summary>
    /// <see cref="AlternativeNames"/> and every source's <see cref="TitleSource.Names"/>: both the
    /// display list and the matching corpus. Computed, so a merge is mostly just relinking sources.
    /// </summary>
    /// <remarks>Complete only when <see cref="Sources"/> is loaded unfiltered.</remarks>
    [NotMapped]
    public List<string> AggregatedNames => AlternativeNames
        .Concat(Sources.SelectMany(s => s.Names))
        .Where(n => !string.IsNullOrWhiteSpace(n))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    public TitleStatus Status { get; set; }

    /// <summary>
    /// <b>User-curated</b> tags, used for franchise grouping. Never derived from sources — source
    /// tags live on <see cref="TitleSource.Tags"/> and are searched separately. Recomputing this
    /// from sources would wipe the user's franchise grouping on every import.
    /// </summary>
    public List<string> Tags { get; set; } = [];

    public List<string> ExternalLinks { get; set; } = [];

    public List<TitleSource> Sources { get; set; } = [];

    public ExternalIds ExternalIds { get; set; } = new();

    /// <summary>Every AniList hit considered during resolution, best first.</summary>
    public List<ExternalIdCandidate> ResolutionCandidates { get; set; } = [];

    /// <summary>Calendar quarter of first airing, from AniList. Display: "Spring 2026".</summary>
    public AiringSeason? AiringSeason { get; set; }

    public int? AiringYear { get; set; }

    /// <summary>
    /// Position in the AniList prequel chain. A comparable integer for matching, <b>not</b> a
    /// season label — see <see cref="Name"/>.
    /// </summary>
    public int? SequelDepth { get; set; }

    public DateTime? AiringStartDate { get; set; }

    public DateTime CreatedAt { get; set; }
}
