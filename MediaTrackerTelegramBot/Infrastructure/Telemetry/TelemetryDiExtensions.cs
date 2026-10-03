using MediaTrackerTelegramBot.Features.TelegramWorker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace MediaTrackerTelegramBot.Infrastructure.Telemetry;

public static class TelemetryDiExtensions
{
	/// <summary>
	/// Traces, metrics and logs over OTLP: each update as one trace, with the Telegram and Core calls
	/// and the SQL it caused as its steps — Core's own spans join the same trace. Exported only when
	/// <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set, so tests and a bare <c>dotnet run</c> send nothing.
	/// </summary>
	public static void AddTelemetry(this IServiceCollection services, IConfiguration configuration)
	{
		var telemetry = services.AddOpenTelemetry()
			.ConfigureResource(resource => resource.AddService("MediaTrackerTelegramBot"))
			.WithTracing(tracing => tracing
				.SetSampler(new ParentBasedSampler(new NoLoneClientCalls()))
				.AddSource(UpdateTelemetry.ActivitySourceName)
				.AddHttpClientInstrumentation()
				.AddNpgsql())
			.WithMetrics(metrics => metrics
				.AddHttpClientInstrumentation()
				.AddNpgsqlInstrumentation())
			.WithLogging();

		if (!string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
			telemetry.UseOtlpExporter();
	}
}
