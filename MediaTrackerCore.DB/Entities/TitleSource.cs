namespace MediaTrackerCore.DB.Entities;

public class TitleSource
{
    public Guid Id { get; set; }

    public Title? Title { get; set; }
    public Guid TitleId { get; set; }

    public bool IsPrimary { get; set; }

    /// <summary>
    /// Priority-ordered names as parsed from this source's post (Ukrainian &gt; Russian &gt;
    /// English &gt; Japanese). Never carries a season marker.
    /// </summary>
    public List<string> Names { get; set; } = [];

    /// <summary>
    /// Season as stated in the release text.
    /// </summary>
    /// <remarks>
    /// <b><c>1</c> means "unspecified".</b> The parser defaults to 1 when the text is silent, so
    /// the value is indistinguishable from unknown and scoring must treat it as near-neutral —
    /// never as agreement, never as conflict. A post for <c>Final Season Part 2</c> contains no
    /// digit and yields 1 while the sequel depth is 6; a naive equality check would penalise a
    /// correct match. Lives here rather than on <see cref="Title"/> because two sources can
    /// legitimately disagree; the scorer takes the maximum across sources.
    /// </remarks>
    public int ParsedSeason { get; set; } = 1;

    /// <summary>Release year from the post, if stated.</summary>
    public int? Year { get; set; }

    public string? Link { get; set; }

    /// <summary>
    /// The forwarded post's text or caption, as the parser read it. With <see cref="ReleaserName"/>
    /// it is the parser's whole input, so a source can be re-derived after a bad merge.
    /// </summary>
    public string? PostText { get; set; }
    public string? ReleaserName { get; set; }
    public string? ChannelId { get; set; }

    public DateTime RegisteredDate { get; set; }
    public DateTime? OriginalDate { get; set; }

    public List<string> Links { get; set; } = [];

    /// <summary>Tags as published by this release team. Distinct from the user's curated
    /// <see cref="Title.Tags"/>; both are searched.</summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>The original post(s) this source was created from. Usually one.</summary>
    public List<RawChannelPost> RawPosts { get; set; } = [];
}
