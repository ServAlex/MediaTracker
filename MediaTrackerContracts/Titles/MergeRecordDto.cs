namespace MediaTrackerContracts.Titles;

/// <summary>A title merged into another, as it can be taken back out.</summary>
/// <param name="SourceCount">Its sources still on the title it went into.</param>
public record MergeRecordDto(Guid Id, Guid LoserTitleId, string LoserName, int SourceCount, DateTime MergedAt, string? MergedBy);
