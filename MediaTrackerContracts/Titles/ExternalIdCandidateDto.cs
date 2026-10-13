namespace MediaTrackerContracts.Titles;

/// <summary>An AniList entry the last resolution considered for a title.</summary>
/// <param name="Name">Romaji, else English, else the id.</param>
public record ExternalIdCandidateDto(int AniListId, string Name, int? Year, int Score);
