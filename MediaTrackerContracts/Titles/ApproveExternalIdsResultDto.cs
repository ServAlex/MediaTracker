namespace MediaTrackerContracts.Titles;

/// <param name="TitleId">The title whose id was approved.</param>
/// <param name="MergedInto">Set when another title already held that id approved, and this one
/// was merged into it: the surviving title, which is the one to show.</param>
public record ApproveExternalIdsResultDto(Guid TitleId, Guid? MergedInto);
