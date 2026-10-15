using Microsoft.Extensions.DependencyInjection;
using MediaTrackerTelegramBot.Features.Duplicates;
using MediaTrackerTelegramBot.Features.ExternalIds;
using MediaTrackerTelegramBot.Features.Inline;
using MediaTrackerTelegramBot.Features.Releases;
using MediaTrackerTelegramBot.Features.Titles;
using MediaTrackerTelegramBot.Messaging;

namespace MediaTrackerTelegramBot;

public static class BotDiExtensions
{
	/// <summary>Messaging and every feature; the tests' hosts call this too, so they cannot miss a service.</summary>
	public static void AddBot(this IServiceCollection services)
	{
		services.AddMessaging();
		services.AddTitles();
		services.AddDuplicates();
		services.AddExternalIds();
		services.AddReleases();
		services.AddInline();
	}
}
