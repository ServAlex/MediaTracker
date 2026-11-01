using Microsoft.Extensions.DependencyInjection;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Features.Titles.Lists;
using MediaTrackerTelegramBot.Features.Titles.StatusReview;
using MediaTrackerTelegramBot.Features.Titles.Tags;

namespace MediaTrackerTelegramBot.Features.Titles;

public static class TitlesDiExtensions
{
	public static void AddTitles(this IServiceCollection services)
	{
		services.AddScoped<TitleDetailsView>();
		services.AddScoped<TitleDetailsInList>();
		services.AddScoped<TitleListPresenter>();
		services.AddScoped<StatusReviewPresenter>();
		services.AddScoped<TitleMessageSender>();
		services.AddScoped<AddTagPrompt>();
		services.AddScoped<RemoveTagMenu>();
	}
}
