using MediaTracker.Ai.ReleaseParsing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MediaTrackerTelegramBot.Infrastructure.Capture;

public static class CaptureDiExtension
{
	/// <summary>
	/// Wraps the Core client, the release parser and the outbound bot client so that driving
	/// the bot by hand writes replayable fixtures. Registers nothing unless Capture:Enabled,
	/// which leaves the normal run untouched.
	/// </summary>
	public static IServiceCollection AddCapture(
		this IServiceCollection services,
		IConfiguration configuration,
		IHttpClientBuilder coreApiBuilder)
	{
		var section = configuration.GetSection(CaptureOptions.SectionName);
		services.Configure<CaptureOptions>(section);

		if (!section.GetValue<bool>(nameof(CaptureOptions.Enabled)))
			return services;

		services.AddSingleton<CaptureWriter>();
		services.AddSingleton<UpdateCaptureCoordinator>();
		services.AddTransient<CoreApiCaptureHandler>();

		coreApiBuilder.AddHttpMessageHandler<CoreApiCaptureHandler>();
		DecorateReleaseParser(services);

		return services;
	}

	private static void DecorateReleaseParser(IServiceCollection services)
	{
		var registered = services.LastOrDefault(d => d.ServiceType == typeof(IReleaseParser))
			?? throw new InvalidOperationException("AddCapture must be called after AddAiModule");

		services.Remove(registered);
		services.AddSingleton<IReleaseParser>(sp => new CapturingReleaseParser(Inner(sp, registered)));
	}

	private static IReleaseParser Inner(IServiceProvider sp, ServiceDescriptor registered) => registered switch
	{
		{ ImplementationInstance: IReleaseParser instance } => instance,
		{ ImplementationFactory: { } factory } => (IReleaseParser)factory(sp),
		// The real parser is internal to the AI module, so it is built by type, not by name.
		{ ImplementationType: { } type } => (IReleaseParser)ActivatorUtilities.CreateInstance(sp, type),
		_ => throw new InvalidOperationException("cannot build the inner IReleaseParser")
	};
}
