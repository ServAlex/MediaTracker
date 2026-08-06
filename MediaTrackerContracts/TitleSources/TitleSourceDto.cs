namespace MediaTrackerContracts.TitleSources;

public record TitleSourceDto(
	Guid Id,
	Guid TitleId,
	bool IsPrimary,
	string? Link,
	string? ReleaserName,
	string? ChannelId,
	DateTime RegisteredDate,
	DateTime? OriginalDate,
	List<string> Links,
	List<string> Tags
);