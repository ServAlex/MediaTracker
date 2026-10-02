namespace MediaTrackerContracts.Duplicates;

/// <param name="WinnerId">Which of the pair survives; the other is merged into it.</param>
public record MergeCandidateDto(Guid WinnerId, string MergedBy);

public record NotDuplicateDto(string DecidedBy);

/// <summary>A "not a duplicate" decision about a pair whose titles both still exist.</summary>
public record VerdictDto(
	Guid Id,
	TitleRefDto TitleA,
	TitleRefDto TitleB,
	int ScoreAtDecision,
	DateTime DecidedAt,
	string? DecidedBy
);
