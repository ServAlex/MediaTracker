namespace MediaTrackerContracts.TitleSources;

/// <summary>The newer post a source now points to, from the same channel.</summary>
public record SourcePostDto(string? Link, string? ReleaserName, DateTime? OriginalDate);
