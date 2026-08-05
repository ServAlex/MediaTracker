namespace MediaTrackerCore.Features.TitleSource;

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

public record CreateTitleSourceDto(
	string? Link,
	string? ReleaserName,
	string? ChannelId,
	DateTime? OriginalDate,
	List<string>? Links,
	List<string>? Tags
);

public record UpdateTitleSourceDto(
	string? Link,
	string? ReleaserName,
	string? ChannelId,
	DateTime? OriginalDate,
	List<string>? Links,
	List<string>? Tags
);