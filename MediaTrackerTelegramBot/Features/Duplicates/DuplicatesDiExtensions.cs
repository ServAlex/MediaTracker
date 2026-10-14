using Microsoft.Extensions.DependencyInjection;
using MediaTrackerTelegramBot.Features.Duplicates.Verdicts;

namespace MediaTrackerTelegramBot.Features.Duplicates;

public static class DuplicatesDiExtensions
{
	public static void AddDuplicates(this IServiceCollection services)
	{
		services.AddScoped<DuplicateReviewPresenter>();
		services.AddScoped<VerdictReviewPresenter>();
	}
}
