namespace MediaTrackerContracts.Status;

/// <summary>How much Core holds and how much background work it has left.</summary>
public record CoreStatusDto(
	int Titles,
	ExternalIdStateCountsDto ExternalIds,
	JobCountsDto ExternalIdLookups,
	JobCountsDto DuplicateDetection);

/// <param name="Unresolved">Not looked up yet.</param>
public record ExternalIdStateCountsDto(int Unresolved, int Provisional, int Approved, int NoMatch);

/// <param name="Queued">Waiting to run, including those waiting out a retry.</param>
/// <param name="Retrying">Of <paramref name="Queued"/>, those that have failed before.</param>
/// <param name="Failed">Gave up for good, and nothing has done the work since.</param>
public record JobCountsDto(int Queued, int Retrying, int Running, int Failed);
