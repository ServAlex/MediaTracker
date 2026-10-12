namespace MediaTrackerContracts.TitleSources;

/// <summary>What parsing a source's post gives it, replacing what an earlier parse gave.</summary>
public record ParsedSourceDto(List<string> Names, int ParsedSeason, int? Year, List<string> Tags);
