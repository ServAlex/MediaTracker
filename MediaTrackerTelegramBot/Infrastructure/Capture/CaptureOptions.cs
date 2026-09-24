namespace MediaTrackerTelegramBot.Infrastructure.Capture;

public sealed class CaptureOptions
{
	public const string SectionName = "Capture";

	public bool Enabled { get; set; }
	public string OutputDirectory { get; set; } = "/captures";
}
