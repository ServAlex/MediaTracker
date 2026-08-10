namespace MediaTrackerContracts.Titles;

public record TitleDto(
	Guid Id,
	string Name,
	TitleStatus Status,
	List<string> AlternativeNames,
	List<string> Tags,
	List<string> ExternalLinks,
	DateTime? AiringStartDate,
	string? MainSourceName = null,
	string? MainSourceLink = null
);