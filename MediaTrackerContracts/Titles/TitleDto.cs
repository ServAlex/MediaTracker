namespace MediaTrackerContracts.Titles;

public record TitleDto(
	Guid Id,
	string Name,
	TitleStatus Status,
	List<string> AlternativeNames,
	List<string> AggregatedNames,
	List<string> Tags,
	List<string> ExternalLinks,
	DateTime? AiringStartDate,
	string? MainSourceName = null,
	string? MainSourceLink = null,
	// optional so the bot still reads a Core that predates it
	ExternalIdsDto? ExternalIds = null,
	/// <summary>Name with the season and year: "Пихкиця, s2 2026".</summary>
	string? DisplayName = null,
	AiringSeason? AiringSeason = null,
	int? AiringYear = null
);