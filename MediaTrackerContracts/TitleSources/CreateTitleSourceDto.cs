namespace MediaTrackerContracts.TitleSources;

public record CreateTitleSourceDto(
	string? Link,
	string? ReleaserName,
	string? ChannelId,
	int ParsedSeason,
	int? Year,
	DateTime? OriginalDate,
	List<string> Names,
	List<string>? Links,
	List<string>? Tags,
	string? PostText
);