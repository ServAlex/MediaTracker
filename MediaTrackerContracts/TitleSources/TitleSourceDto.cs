namespace MediaTrackerContracts.TitleSources;

public record TitleSourceDto(
	Guid Id,
	Guid TitleId,
	bool IsPrimary,
	string? Link,
	string? ReleaserName,
	string? ChannelId,
	int ParsedSeason,
	int? Year,
	DateTime RegisteredDate,
	DateTime? OriginalDate,
	List<string> Names,
	List<string> Links,
	List<string> Tags,
	// the post as it was forwarded, for reparsing; single-source reads only
	string? PostText = null
);