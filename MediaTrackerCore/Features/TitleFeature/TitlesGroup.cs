using FastEndpoints;

namespace MediaTrackerCore.Features.TitleFeature;

public sealed class TitlesGroup : Group
{
	public TitlesGroup() => Configure("titles", ep => ep.Description(d => d.WithTags("Titles")));
}
