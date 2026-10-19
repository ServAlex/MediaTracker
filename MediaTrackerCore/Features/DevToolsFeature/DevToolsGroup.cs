using FastEndpoints;

namespace MediaTrackerCore.Features.DevToolsFeature;

public sealed class DevToolsGroup : Group
{
	public DevToolsGroup() => Configure("dev", ep => ep.Description(d => d.WithTags("DevTools")));
}
