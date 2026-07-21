namespace MediaTrackerCore.Infrastructure;

public class Configuration
{
	public required ConnectionStringsSection ConnectionStrings { get; set; }
}

public sealed class ConnectionStringsSection
{
	public required string CoreContext { get; set; }
}