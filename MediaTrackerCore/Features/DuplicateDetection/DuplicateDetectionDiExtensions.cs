using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;

namespace MediaTrackerCore.Features.DuplicateDetection;

public static class DuplicateDetectionDiExtensions
{
    public static IServiceCollection AddDuplicateDetection(this IServiceCollection services) =>
        services.AddBackgroundJobHandler<DetectDuplicatesHandler>(BackgroundJobKind.DetectDuplicates);
}
