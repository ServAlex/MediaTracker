namespace MediaTrackerContracts.Duplicates;

public enum MatchCandidateState
{
	Pending,
	Resolved,

	/// <summary>Superseded — one side was merged away before review. Unused: a merged-away title's candidates are deleted with it.</summary>
	Stale
}
