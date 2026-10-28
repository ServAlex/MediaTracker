using System.Diagnostics;
using System.Reflection;
using FastEndpoints;
using MediaTrackerContracts.Status;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MediaTrackerCore.Features.StatusFeature;

/// <summary>Which build is running, for the bot's /system.</summary>
public sealed class GetSystemInfoEndpoint(IWebHostEnvironment environment) : EndpointWithoutRequest<Ok<SystemInfoDto>>
{
	public override void Configure()
	{
		Get("/system");
		Description(d => d.WithTags("Status"));
	}

	public override Task<Ok<SystemInfoDto>> ExecuteAsync(CancellationToken ct) =>
		Task.FromResult(TypedResults.Ok(new SystemInfoDto(
			typeof(GetSystemInfoEndpoint).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
			?? "unknown",
			environment.EnvironmentName,
			Process.GetCurrentProcess().StartTime)));
}
