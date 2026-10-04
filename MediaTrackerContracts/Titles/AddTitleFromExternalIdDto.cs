namespace MediaTrackerContracts.Titles;

/// <param name="AddedBy">Recorded as the approval: an entry someone picked is a checked one.</param>
public record AddTitleFromExternalIdDto(ExternalIdSource Source, int Id, string AddedBy);
