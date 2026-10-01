namespace MediaTrackerContracts.Duplicates;

/// <param name="Titles">Titles in the database.</param>
/// <param name="Queued">Detection jobs this sweep added; the rest already had one waiting.</param>
public record SweepResultDto(int Titles, int Queued);
