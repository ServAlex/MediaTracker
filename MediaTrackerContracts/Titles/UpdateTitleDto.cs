
namespace MediaTrackerContracts.Titles;

public record UpdateTitleDto(
	string Name,
	TitleStatus Status,
	List<string>? AlternativeNames,
	List<string>? Tags,
	List<string>? ExternalLinks,
	DateTime? AiringStartDate
);