using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace MediaTrackerCore.Infrastructure.Telemetry;

public static class TelemetryDiExtensions
{
    /// <summary>
    /// Traces, metrics and logs over OTLP: each request or background job as one trace, with the
    /// SQL and outgoing HTTP it caused as its steps. Exported only when
    /// <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set, so tests and a bare <c>dotnet run</c> send nothing.
    /// </summary>
    public static void AddTelemetry(this WebApplicationBuilder builder)
    {
        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("MediaTrackerCore"))
            .WithTracing(tracing => tracing
                .SetSampler(new ParentBasedSampler(new NoLoneClientCalls()))
                .AddSource(BackgroundJobProcessor.ActivitySourceName)
                // the Compose healthcheck calls it every few seconds
                .AddAspNetCoreInstrumentation(options => options.Filter = http => http.Request.Path != "/health")
                .AddHttpClientInstrumentation()
                .AddNpgsql())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddNpgsqlInstrumentation())
            .WithLogging();

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            telemetry.UseOtlpExporter();
    }
}
