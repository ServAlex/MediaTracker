namespace MediaTrackerCore.Features.MergeFeature;

public static class MergeDiExtensions
{
	public static void AddMergeServices(this IServiceCollection services)
	{
		services.AddScoped<TitleMerger>();
		services.AddScoped<TitleMergeUndoer>();
	}
}
