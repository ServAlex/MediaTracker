namespace MediaTrackerContracts.Titles;

/// <summary>
/// Identifiers resolved against the external databases. Ids rather than URLs: composing a
/// link is the consumer's business.
/// </summary>
/// <param name="Candidates">AniList entries the last resolution considered; with <c>NoMatch</c>, none or all too weak.</param>
/// <param name="BestScore">The best of them, 0–100.</param>
/// <param name="Tied">With <c>NoMatch</c>: the best was shared, so none was chosen.</param>
/// <param name="Lookup">A resolution queued, running or failed, when there is one. Single-title reads only.</param>
public record ExternalIdsDto(
	int? AniListId,
	int? MalId,
	int? AniDbId,
	ResolutionState State,
	DateTime? ResolvedAt,
	string? ApprovedBy,
	int Candidates = 0,
	int? BestScore = null,
	bool Tied = false,
	ExternalIdLookupDto? Lookup = null
);

public record ExternalIdLookupDto(ExternalIdLookupState State, string? Error = null);

public enum ExternalIdLookupState
{
	Queued,
	Running,

	/// <summary>Parked after its last retry; the title keeps whatever it had before.</summary>
	Failed
}
