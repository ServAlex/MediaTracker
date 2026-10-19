using FastEndpoints;

namespace MediaTrackerCore.Features.DuplicateDetection;

public sealed class DuplicatesGroup : Group
{
	public DuplicatesGroup() => Configure("duplicates", ep => ep.Description(d => d.WithTags("Duplicates")));
}
