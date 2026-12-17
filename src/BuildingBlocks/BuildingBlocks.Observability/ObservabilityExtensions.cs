using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace BuildingBlocks.Observability;

public static class ObservabilityExtensions
{
    // ActivitySource / Meter names that libraries in this solution publish under.
    // They already create spans; OpenTelemetry only records the sources it is told to listen to.
    private static readonly string[] TraceSources =
    [
        "MassTransit",   // publish + consume spans, carries the trace across RabbitMQ
        "Npgsql",        // PostgreSQL commands (Catalog, Basket through Marten)
    ];

    private static readonly string[] Meters =
    [
        "MassTransit",
    ];

    /// <summary>
    /// Traces, metrics and logs for one service, exported over OTLP.
    /// Export only happens when OTEL_EXPORTER_OTLP_ENDPOINT is set (docker-compose sets it),
    /// so tests and plain `dotnet run` work without a collector.
    /// </summary>
    public static IHostApplicationBuilder AddEshopObservability(this IHostApplicationBuilder builder)
    {
        // OTEL_SERVICE_NAME comes from docker-compose; fall back to the assembly name
        var serviceName = builder.Configuration["OTEL_SERVICE_NAME"] ?? builder.Environment.ApplicationName;

        // Logs: same pipeline, so every log line carries the TraceId/SpanId of the request
        builder.Logging.AddOpenTelemetry(o =>
        {
            o.IncludeFormattedMessage = true;
            o.IncludeScopes = true;
        });

        var otel = builder.Services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(serviceName))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation(o =>
                    // Health checks run every few seconds: don't fill the trace view with them
                    o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health"))
                .AddHttpClientInstrumentation()   // YARP forwarding, Basket → Catalog, Basket → Discount (gRPC runs on HttpClient)
                .AddSource(TraceSources))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()   // request rate, duration, status codes
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()      // GC, thread pool, exceptions
                .AddMeter(Meters));

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            otel.UseOtlpExporter();   // reads OTEL_EXPORTER_OTLP_ENDPOINT / _PROTOCOL; covers traces, metrics and logs

        return builder;
    }
}
