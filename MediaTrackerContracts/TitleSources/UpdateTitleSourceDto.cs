namespace MediaTrackerContracts.TitleSources;

public record UpdateTitleSourceDto(
	string? Link,
	string? ReleaserName,
	string? ChannelId,
	DateTime? OriginalDate,
	List<string>? Links,
	List<string>? Tags
);