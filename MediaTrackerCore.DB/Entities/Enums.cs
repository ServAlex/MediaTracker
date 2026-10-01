namespace MediaTrackerCore.DB.Entities;

/// <summary>Calendar quarter from AniList. Display only — unrelated to ordinal season position.</summary>
public enum AiringSeason
{
    Winter,
    Spring,
    Summer,
    Fall
}

public enum MatchVerdict
{
    Duplicate,
    NotDuplicate
}

public enum NotificationKind
{
    DuplicatesDetected,
    ExternalIdNeedsApproval,
    TitlesMerged
}