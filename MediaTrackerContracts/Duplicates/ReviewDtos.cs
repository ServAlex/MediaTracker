namespace MediaTrackerContracts.Duplicates;

/// <param name="WinnerId">Which of the pair survives; the other is merged into it.</param>
public record MergeCandidateDto(Guid WinnerId, string MergedBy);

public record NotDuplicateDto(string DecidedBy);
