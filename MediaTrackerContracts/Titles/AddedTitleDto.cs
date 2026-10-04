namespace MediaTrackerContracts.Titles;

/// <param name="AlreadyTracked">A title already had the entry approved, and <paramref name="TitleId"/> is that one.</param>
public record AddedTitleDto(Guid TitleId, bool AlreadyTracked);
