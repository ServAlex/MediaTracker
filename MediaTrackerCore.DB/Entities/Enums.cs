namespace MediaTrackerCore.DB.Entities;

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

/// <summary>Calendar quarter from AniList. Display only — unrelated to ordinal season position.</summary>
public enum AiringSeason
{
    Winter,
    Spring,
    Summer,
    Fall
}

public enum MatchTier
{
    /// <summary>Score below the storage floor. Never persisted.</summary>
    Discarded,
    Weak,
    Probable,
    Strong,

    /// <summary>Approved external IDs agree. Auto-merged without review.</summary>
    Certain
}

public enum MatchVerdict
{
    Duplicate,
    NotDuplicate
}

public enum MatchCandidateState
{
    Pending,
    Resolved,

    /// <summary>Superseded — one side was merged away before review.</summary>
    Stale
}

public enum NotificationKind
{
    DuplicatesDetected,
    ExternalIdNeedsApproval,
    TitlesMerged
}

public enum BackgroundJobKind
{
    ResolveExternalIds,
    DetectDuplicates
}

public enum BackgroundJobState
{
    Pending,
    Running,
    Succeeded,
    Failed
}
