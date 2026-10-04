using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using MediaTrackerContracts.Titles;

namespace MediaTrackerCore.DB.Entities;

public class Title
{
    public Guid Id { get; set; }

    /// <summary>
    /// The name, without season or year: those are added when it is shown (<c>"Пихкиця, s2 2026"</c>),
    /// from <see cref="Season"/> and <see cref="Year"/>. Seeded at creation from the first source
    /// name, and editable afterwards.
    /// </summary>
    [Required]
    [StringLength(500)]
    public required string Name { get; set; }

    /// <summary>
    /// Names people gave the title: entered by hand, or an edited <see cref="Name"/> rescued from a
    /// title merged into this one. Machine writers never touch it.
    /// </summary>
    /// <remarks>This is not the whole matching corpus — see <see cref="AggregatedNames"/>.</remarks>
    public List<string> AlternativeNames { get; set; } = [];

    /// <summary>
    /// The names of the AniList entry the title is matched to. Replaced whenever the match changes
    /// and cleared when there is none, so a wrong match leaves nothing behind.
    /// </summary>
    public List<string> ExternalNames { get; set; } = [];

    /// <summary>
    /// <see cref="AlternativeNames"/>, <see cref="ExternalNames"/> and every source's
    /// <see cref="TitleSource.Names"/>: both the display list and the matching corpus. Computed, so
    /// a merge is mostly just relinking sources.
    /// </summary>
    /// <remarks>Complete only when <see cref="Sources"/> is loaded unfiltered.</remarks>
    [NotMapped]
    public List<string> AggregatedNames => AlternativeNames
        .Concat(ExternalNames)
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

    /// <summary>Highest season a source stated; <c>1</c> means unspecified.</summary>
    /// <remarks>Needs <see cref="Sources"/> loaded unfiltered.</remarks>
    [NotMapped]
    public int Season => Sources.Select(s => s.ParsedSeason).DefaultIfEmpty(1).Max();

    /// <summary>AniList's airing year, else the earliest year a source stated.</summary>
    /// <remarks>Needs <see cref="Sources"/> loaded unfiltered.</remarks>
    [NotMapped]
    public int? Year => AiringYear ?? Sources.Where(s => s.Year is not null).Min(s => s.Year);

    public DateTime CreatedAt { get; set; }
}
