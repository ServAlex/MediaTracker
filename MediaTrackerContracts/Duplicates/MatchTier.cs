namespace MediaTrackerContracts.Duplicates;

/// <summary>Bands over a duplicate score. See duplicate-detection.md, Scoring.</summary>
public enum MatchTier
{
	/// <summary>Score below the storage floor. Never persisted.</summary>
	Discarded,
	Weak,
	Probable,
	Strong,

	/// <summary>
	/// Approved external IDs agree. Detection never produces it: approving an id another title
	/// already has approved merges the two instead.
	/// </summary>
	Certain
}
