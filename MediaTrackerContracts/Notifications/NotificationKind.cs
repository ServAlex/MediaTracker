namespace MediaTrackerContracts.Notifications;

public enum NotificationKind
{
	/// <summary>A pair reached the Strong tier. Payload: candidate id, both title ids, score.</summary>
	DuplicatesDetected,
	ExternalIdNeedsApproval,
	TitlesMerged
}
