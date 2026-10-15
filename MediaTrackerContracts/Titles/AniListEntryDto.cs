namespace MediaTrackerContracts.Titles;

/// <summary>An AniList entry a search found.</summary>
/// <param name="Name">Romaji, else English, else the id.</param>
/// <param name="TrackedBy">The title that has the entry approved, when one does.</param>
public record AniListEntryDto(int AniListId, string Name, int? Year, string? Format, Guid? TrackedBy);
