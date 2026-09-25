namespace MediaTrackerContracts.Titles;

/// <param name="ApprovedBy">Who confirmed it — recorded on the title, not just the fact of it.</param>
public record ApproveExternalIdsDto(string ApprovedBy);
