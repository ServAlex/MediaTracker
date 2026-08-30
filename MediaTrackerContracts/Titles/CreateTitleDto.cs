using MediaTrackerContracts.TitleSources;

namespace MediaTrackerContracts.Titles;

public record CreateTitleDto(
	string Name,
	TitleStatus Status,
	List<string>? AlternativeNames,
	List<string>? Tags,
	List<string>? ExternalLinks,
	DateTime? AiringStartDate,
	List<CreateTitleSourceDto> Sources
);