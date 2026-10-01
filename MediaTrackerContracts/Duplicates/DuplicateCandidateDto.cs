namespace MediaTrackerContracts.Duplicates;

/// <summary>A proposed duplicate pair, with the facts its score came from.</summary>
public record DuplicateCandidateDto(
	Guid Id,
	TitleRefDto TitleA,
	TitleRefDto TitleB,
	int Score,
	MatchTier Tier,
	MatchCandidateState State,
	List<MatchEvidenceDto> Evidence,
	DateTime DetectedAt
);

public record TitleRefDto(Guid Id, string Name);

public record MatchEvidenceDto(string Code, string Detail, int Weight);
