namespace MediaTrackerContracts.Titles;

/// <summary>
/// How much trust an external-ID resolution carries. Load-bearing evidence, not metadata:
/// a matching AniList ID is decisive only when BOTH titles are <see cref="Approved"/>. If either
/// is <see cref="Provisional"/>, the same match is strong evidence that still goes to review —
/// otherwise two titles resolved to the same wrong entry would auto-merge silently.
/// </summary>
public enum ResolutionState
{
	/// <summary>No resolution attempted yet.</summary>
	Unresolved,

	/// <summary>Top candidate written automatically. Never decisive on its own.</summary>
	Provisional,

	/// <summary>A human confirmed this ID.</summary>
	Approved,

	/// <summary>Resolution ran and found nothing plausible. Distinct from Unresolved.</summary>
	NoMatch
}
