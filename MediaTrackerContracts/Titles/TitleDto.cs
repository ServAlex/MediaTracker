namespace MediaTrackerContracts.Titles;

/// <param name="ExternalNames">The matched AniList entry's names, also part of <c>AggregatedNames</c>.</param>
/// <param name="DisplayName">Name with the season and year: "Пихкиця, s2 2026", "2026?" while the AniList id is unapproved.</param>
public record TitleDto(
	Guid Id,
	string Name,
	TitleStatus Status,
	List<string> AlternativeNames,
	List<string> AggregatedNames,
	List<string> ExternalNames,
	List<string> Tags,
	List<string> ExternalLinks,
	DateTime? AiringStartDate,
	string? MainSourceName = null,
	string? MainSourceLink = null,
	// optional so the bot still reads a Core that predates it
	ExternalIdsDto? ExternalIds = null,
	string? DisplayName = null,
	AiringSeason? AiringSeason = null,
	int? AiringYear = null
);