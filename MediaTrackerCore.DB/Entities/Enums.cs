namespace MediaTrackerCore.DB.Entities;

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