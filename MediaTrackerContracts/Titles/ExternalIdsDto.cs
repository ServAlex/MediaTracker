namespace MediaTrackerContracts.Titles;

/// <summary>
/// Identifiers resolved against the external databases. Ids rather than URLs: composing a
/// link is the consumer's business.
/// </summary>
public record ExternalIdsDto(
	int? AniListId,
	int? MalId,
	int? AniDbId,
	ResolutionState State,
	DateTime? ResolvedAt,
	string? ApprovedBy
);
