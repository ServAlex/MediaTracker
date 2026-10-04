namespace MediaTrackerContracts.Titles;

/// <param name="SetBy">Who chose it — recorded as the approval, since a typed id is a checked one.</param>
public record SetExternalIdDto(ExternalIdSource Source, int Id, string SetBy);
