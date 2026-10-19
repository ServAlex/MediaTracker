using FastEndpoints;

namespace MediaTrackerCore.Features.TitleSourceFeature;

public sealed class TitleSourcesGroup : Group
{
	public const string Tag = "TitleSources";

	public TitleSourcesGroup() => Configure("title-sources", ep => ep.Description(d => d.WithTags(Tag)));
}
