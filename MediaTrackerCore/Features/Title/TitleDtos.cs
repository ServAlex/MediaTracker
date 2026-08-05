using System.ComponentModel.DataAnnotations;
using MediaTrackerCore.DB.Enums;

namespace MediaTrackerCore.Features.Title;

public record TitleDto(
	Guid Id,
	string Name,
	TitleStatus Status,
	List<string> AlternativeNames,
	List<string> Tags,
	List<string> ExternalLinks,
	DateTime? AiringStartDate
);

public record CreateTitleDto(
	[property: Required, StringLength(255)] string Name,
	TitleStatus Status,
	List<string>? AlternativeNames,
	List<string>? Tags,
	List<string>? ExternalLinks,
	DateTime? AiringStartDate
);

public record UpdateTitleDto(
	[property: Required, StringLength(255)] string Name,
	TitleStatus Status,
	List<string>? AlternativeNames,
	List<string>? Tags,
	List<string>? ExternalLinks,
	DateTime? AiringStartDate
);