namespace MediaTrackerCore.Features.TitleFeature;

public static class TitleDiExtensions
{
	public static void AddTitleServices(this IServiceCollection services)
	{
		services.AddScoped<TitleMapper>();
	}
}
