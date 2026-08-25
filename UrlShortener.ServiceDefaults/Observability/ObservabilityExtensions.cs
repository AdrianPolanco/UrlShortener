using System.Diagnostics;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;

namespace UrlShortener.ServiceDefaults.Observability;

/// <summary>
/// Shared traces/metrics/logs wiring for every service in the platform. Each service
/// keeps its own domain-specific instrumentation (Npgsql, business Meters, custom
/// ActivitySources) out of this class and layers it on via the configure* delegates —
/// this only owns what genuinely doesn't vary between services: the resource, the
/// propagator, the OTLP exporters, and the ASP.NET Core / runtime / HttpClient
/// instrumentation.
/// </summary>
public static class ObservabilityExtensions
{
    public static IServiceCollection AddDefaultObservability(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        string serviceName,
        Action<TracerProviderBuilder>? configureTracing = null,
        Action<MeterProviderBuilder>? configureMetrics = null,
        Action<LoggerConfiguration>? configureLogging = null)
    {
        services.AddOptions<OpenTelemetryOptions>()
            .BindConfiguration(OpenTelemetryOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Both the OTel SDK pipeline and the Serilog sink are built once, at startup —
        // neither supports being torn down and rebuilt when configuration changes, so
        // there is no IOptionsMonitor hot-reload to wire up here. Reading the section
        // eagerly (rather than resolving IOptions<T> later) keeps that limitation
        // visible instead of implying live reload that doesn't actually happen.
        var options = configuration.GetSection(OpenTelemetryOptions.SectionName).Get<OpenTelemetryOptions>()
            ?? throw new InvalidOperationException(
                $"Missing required configuration section '{OpenTelemetryOptions.SectionName}'.");

        // The single source of truth for resource identity: fed into both the OTel
        // SDK's ConfigureResource and the Serilog OTLP sink's ResourceAttributes, so
        // logs can never disagree with traces/metrics about which service emitted them
        // (that mismatch is exactly what made Loki show "UrlShortener.Auth" while
        // Prometheus showed "unknown_service:UrlShortener.Auth").
        var resourceAttributes = BuildResourceAttributes(serviceName, options, environment);

        services.AddMetrics();
        services.AddSingleton(_ => new ActivitySource(serviceName));

        services.AddSerilog((serviceProvider, loggerConfiguration) =>
        {
            loggerConfiguration
                .ReadFrom.Configuration(configuration)
                .ReadFrom.Services(serviceProvider)
                .WriteTo.OpenTelemetry(sink =>
                {
                    sink.LogsEndpoint = options.Endpoint.ToString();
                    sink.Protocol = options.Protocol.ToSerilogProtocol();
                    sink.ResourceAttributes = resourceAttributes;
                });

            configureLogging?.Invoke(loggerConfiguration);
        });

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddAttributes(resourceAttributes))
            .WithTracing(tracing =>
            {
                tracing
                    .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(options.SamplingRatio)))
                    .AddSource(serviceName)
                    .AddAspNetCoreInstrumentation(aspnet =>
                    {
                        aspnet.Filter = context => !context.Request.Path
                            .StartsWithSegments(ObservabilityDefaults.HealthPathPrefix);
                        aspnet.RecordException = true;
                    })
                    .AddHttpClientInstrumentation();

                configureTracing?.Invoke(tracing);

                tracing.AddOtlpExporter(exporter => Configure(exporter, options));
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter(serviceName)
                    .AddRuntimeInstrumentation()
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation();

                configureMetrics?.Invoke(metrics);

                metrics.AddOtlpExporter(exporter => Configure(exporter, options));
            });

        return services;
    }

    private static void Configure(OtlpExporterOptions exporter, OpenTelemetryOptions options)
    {
        exporter.Endpoint = options.Endpoint;
        exporter.Protocol = options.Protocol.ToExporterProtocol();
    }

    private static Dictionary<string, object> BuildResourceAttributes(
        string serviceName, OpenTelemetryOptions options, IHostEnvironment environment) => new()
        {
            ["service.name"] = serviceName,
            ["service.namespace"] = options.ServiceNamespace,
            ["service.version"] = GetServiceVersion(),
            // Explicit, not autogenerated: ResourceBuilder.AddService(autoGenerateServiceInstanceId: true)
            // mints a new GUID on every process restart, which fragments `dotnet run`
            // restarts into a new Prometheus series each time. MachineName keeps it stable
            // for local development, where one instance per machine is the norm.
            ["service.instance.id"] = Environment.MachineName,
            // Current semantic-conventions name (deployment.environment.name), not the
            // deprecated deployment.environment — also what Loki 3.x promotes to an index
            // label by default.
            ["deployment.environment.name"] = environment.EnvironmentName
        };

    private static string GetServiceVersion() =>
        Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "0.0.0";
}
