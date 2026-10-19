namespace MediaTrackerCore.Features.TitleSourceFeature;

public static class TitleSourceDiExtensions
{
	public static void AddTitleSourceServices(this IServiceCollection services)
	{
		services.AddScoped<TitleSourceMapper>();
	}
}
