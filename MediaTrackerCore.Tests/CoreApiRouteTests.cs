using System.Reflection;
using System.Text.RegularExpressions;
using MediaTrackerContracts;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Refit;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed partial class CoreApiRouteTests(CoreFixture core)
{
	[Fact]
	public void Every_call_the_client_makes_has_an_endpoint()
	{
		var served = core.Services.GetRequiredService<EndpointDataSource>().Endpoints
			.OfType<RouteEndpoint>()
			.SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
				.Select(method => $"{method} {Normalize(e.RoutePattern.RawText!)}"))
			.ToHashSet();

		var called = typeof(ICoreApi).GetMethods()
			.Select(m => m.GetCustomAttribute<HttpMethodAttribute>()!)
			.Select(a => $"{a.Method.Method} {Normalize(a.Path)}");

		Assert.DoesNotContain(called, call => !served.Contains(call));
	}

	// Parameter names and constraints are the server's own business; only the shape is shared.
	private static string Normalize(string path) => "/" + RouteParameter().Replace(path.Trim('/'), "{}");

	[GeneratedRegex(@"\{[^}]+\}")]
	private static partial Regex RouteParameter();
}
