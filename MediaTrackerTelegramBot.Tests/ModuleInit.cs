using System.Globalization;
using System.Runtime.CompilerServices;

namespace MediaTrackerTelegramBot.Tests;

public static class ModuleInit
{
	[ModuleInitializer]
	public static void Init()
	{
		// The handler interpolates DateTime straight into replies, so the snapshot only
		// holds still if the culture does.
		CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

		// Guids and timestamps that vary are handled where they arise, in Snapshot.Build.
		VerifierSettings.DontScrubGuids();
		VerifierSettings.DontScrubDateTimes();
		Verifier.UseSourceFileRelativeDirectory("Snapshots");
	}
}
