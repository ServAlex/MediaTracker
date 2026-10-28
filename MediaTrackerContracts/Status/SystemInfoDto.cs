namespace MediaTrackerContracts.Status;

/// <param name="Version">The release and the commit built, as "2026.10.27+abc1234"; "dev+…" for a local build.</param>
public record SystemInfoDto(string Version, string Environment, DateTimeOffset StartedAt);
