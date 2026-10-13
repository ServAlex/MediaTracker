using MediaTrackerContracts.TitleSources;

namespace MediaTrackerContracts.Titles;

public record CreateTitleDto(
	string Name,
	TitleStatus Status,
	List<string> AlternativeNames,
	List<string> Tags,
	List<string> ExternalLinks,
	List<CreateTitleSourceDto> Sources
);